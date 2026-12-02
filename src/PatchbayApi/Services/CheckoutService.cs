using PatchbayApi.Data;
using PatchbayApi.Models;
using Microsoft.EntityFrameworkCore;

namespace PatchbayApi.Services;

/// <summary>
/// Every write to a Checkout goes through here, never directly through the
/// DbContext from a controller — this is the one place the two rules below
/// are enforced, so REST callers can't ever drift out of sync with each other.
/// </summary>
public class CheckoutService : ICheckoutService
{
    private readonly AppDbContext _db;

    public CheckoutService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<Checkout> CreateCheckoutAsync(
        int equipmentId, int memberId, DateTime checkedOutAtUtc, DateTime dueAtUtc)
    {
        if (dueAtUtc <= checkedOutAtUtc)
        {
            throw new CheckoutConflictException("Due time must be after checkout time.");
        }

        var equipment = await _db.Equipment.FindAsync(equipmentId)
            ?? throw new CheckoutConflictException($"Equipment {equipmentId} does not exist.");

        var member = await _db.Members.FindAsync(memberId)
            ?? throw new CheckoutConflictException($"Member {memberId} does not exist.");

        // Rule 1 — Conflict Guard.
        // The same physical item can't be double-booked for overlapping windows.
        // Half-open interval overlap test: two intervals [s1, e1) and [s2, e2)
        // overlap iff s1 < e2 AND s2 < e1. A booking that ends exactly when the
        // next one starts is NOT a conflict (back-to-back is fine).
        var overlaps = await _db.Checkouts
            .Where(c => c.EquipmentId == equipmentId && c.ReturnedAtUtc == null)
            .Where(c => checkedOutAtUtc < c.DueAtUtc && c.CheckedOutAtUtc < dueAtUtc)
            .AnyAsync();

        if (overlaps)
        {
            throw new CheckoutConflictException(
                $"'{equipment.Name}' is already booked over part of that window.");
        }

        // Rule 2 — role-based concurrent-checkout cap.
        var activeCount = await _db.Checkouts
            .CountAsync(c => c.MemberId == memberId && c.ReturnedAtUtc == null);

        if (activeCount >= member.MaxConcurrentCheckouts)
        {
            throw new CheckoutConflictException(
                $"{member.Name} already has {activeCount} active checkout(s); " +
                $"the cap for a {member.Role} is {member.MaxConcurrentCheckouts}.");
        }

        var checkout = new Checkout
        {
            EquipmentId = equipmentId,
            MemberId = memberId,
            CheckedOutAtUtc = checkedOutAtUtc,
            DueAtUtc = dueAtUtc
        };

        _db.Checkouts.Add(checkout);
        await _db.SaveChangesAsync();
        return checkout;
    }

    public async Task<Checkout> ReturnCheckoutAsync(int checkoutId)
    {
        var checkout = await _db.Checkouts.FindAsync(checkoutId)
            ?? throw new CheckoutConflictException($"Checkout {checkoutId} does not exist.");

        if (checkout.ReturnedAtUtc.HasValue)
        {
            throw new CheckoutConflictException("This checkout was already returned.");
        }

        checkout.ReturnedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return checkout;
    }

    public async Task<IReadOnlyList<Checkout>> GetOverdueAsync()
    {
        var now = DateTime.UtcNow;
        return await _db.Checkouts
            .Include(c => c.Equipment)
            .Include(c => c.Member)
            .Where(c => c.ReturnedAtUtc == null && c.DueAtUtc < now)
            .ToListAsync();
    }

    /// <summary>
    /// For every item: is it free for [fromUtc, toUtc)? Uses the same half-open overlap rule
    /// as the conflict guard, so what the UI shows as free is exactly what a booking accepts.
    /// </summary>
    public async Task<IReadOnlyList<EquipmentAvailability>> GetAvailabilityAsync(DateTime fromUtc, DateTime toUtc)
    {
        if (toUtc <= fromUtc)
        {
            throw new CheckoutConflictException("The end of the window must be after its start.");
        }

        var equipment = await _db.Equipment.OrderBy(e => e.Name).ToListAsync();

        var busy = await _db.Checkouts
            .Where(c => c.ReturnedAtUtc == null)
            .Where(c => fromUtc < c.DueAtUtc && c.CheckedOutAtUtc < toUtc)
            .ToListAsync();

        // Grouped in memory: MAX over a DateTime column is not translated the same way by
        // every EF Core provider, and this result set is small.
        var busyUntil = busy
            .GroupBy(c => c.EquipmentId)
            .ToDictionary(g => g.Key, g => g.Max(c => c.DueAtUtc));

        return equipment
            .Select(e => busyUntil.TryGetValue(e.Id, out var until)
                ? new EquipmentAvailability(e, false, until)
                : new EquipmentAvailability(e, true, null))
            .ToList();
    }
}
