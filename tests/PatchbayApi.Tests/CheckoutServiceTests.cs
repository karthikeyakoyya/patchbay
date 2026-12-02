using PatchbayApi.Data;
using PatchbayApi.Models;
using PatchbayApi.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace PatchbayApi.Tests;

/// <summary>
/// Uses a real in-memory SQLite connection (not EF's InMemory provider), so the
/// actual LINQ-to-SQL translation for the overlap query is exercised, not a
/// fake in-process substitute that can silently accept queries SQLite would reject.
/// </summary>
public class CheckoutServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly CheckoutService _service;

    public CheckoutServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();
        _service = new CheckoutService(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private (Equipment eq, Member m) SeedOne(MemberRole role = MemberRole.Member)
    {
        var eq = new Equipment { Name = "Test Mic", Category = EquipmentCategory.Microphone };
        var m = new Member { Name = "Test Member", Role = role };
        _db.Equipment.Add(eq);
        _db.Members.Add(m);
        _db.SaveChanges();
        return (eq, m);
    }

    [Fact]
    public async Task CreateCheckout_Succeeds_ForNonOverlappingWindow()
    {
        var (eq, m) = SeedOne();
        var start = DateTime.UtcNow;
        var end = start.AddHours(2);

        var checkout = await _service.CreateCheckoutAsync(eq.Id, m.Id, start, end);

        Assert.NotNull(checkout);
        Assert.Equal(CheckoutStatus.Active, checkout.Status);
    }

    [Fact]
    public async Task CreateCheckout_Throws_WhenWindowsOverlap()
    {
        var (eq, m) = SeedOne();
        var start = DateTime.UtcNow;
        await _service.CreateCheckoutAsync(eq.Id, m.Id, start, start.AddHours(3));

        var overlapStart = start.AddHours(1);
        var overlapEnd = start.AddHours(4);

        await Assert.ThrowsAsync<CheckoutConflictException>(() =>
            _service.CreateCheckoutAsync(eq.Id, m.Id, overlapStart, overlapEnd));
    }

    [Fact]
    public async Task CreateCheckout_Succeeds_ForBackToBackWindows()
    {
        // Boundary case: one booking ending exactly when the next begins must
        // NOT be flagged as a conflict (half-open interval semantics).
        var (eq, m) = SeedOne();
        var start = DateTime.UtcNow;
        var firstEnd = start.AddHours(2);

        await _service.CreateCheckoutAsync(eq.Id, m.Id, start, firstEnd);
        var second = await _service.CreateCheckoutAsync(eq.Id, m.Id, firstEnd, firstEnd.AddHours(2));

        Assert.NotNull(second);
    }

    [Fact]
    public async Task CreateCheckout_Throws_WhenRoleCapExceeded()
    {
        var m = new Member { Name = "Capped Member", Role = MemberRole.Member }; // cap = 2
        var eq1 = new Equipment { Name = "Mic 1", Category = EquipmentCategory.Microphone };
        var eq2 = new Equipment { Name = "Mic 2", Category = EquipmentCategory.Microphone };
        var eq3 = new Equipment { Name = "Mic 3", Category = EquipmentCategory.Microphone };
        _db.Members.Add(m);
        _db.Equipment.AddRange(eq1, eq2, eq3);
        _db.SaveChanges();

        var start = DateTime.UtcNow;
        await _service.CreateCheckoutAsync(eq1.Id, m.Id, start, start.AddHours(1));
        await _service.CreateCheckoutAsync(eq2.Id, m.Id, start, start.AddHours(1));

        await Assert.ThrowsAsync<CheckoutConflictException>(() =>
            _service.CreateCheckoutAsync(eq3.Id, m.Id, start, start.AddHours(1)));
    }

    [Fact]
    public async Task ReturnCheckout_MarksReturned_AndFreesTheSlot()
    {
        var (eq, m) = SeedOne();
        var start = DateTime.UtcNow;
        var checkout = await _service.CreateCheckoutAsync(eq.Id, m.Id, start, start.AddHours(2));

        var returned = await _service.ReturnCheckoutAsync(checkout.Id);
        Assert.Equal(CheckoutStatus.Returned, returned.Status);

        // The same window should be bookable again now that it's returned.
        var again = await _service.CreateCheckoutAsync(eq.Id, m.Id, start, start.AddHours(2));
        Assert.NotNull(again);
    }

    [Fact]
    public async Task ReturnCheckout_Throws_WhenAlreadyReturned()
    {
        var (eq, m) = SeedOne();
        var start = DateTime.UtcNow;
        var checkout = await _service.CreateCheckoutAsync(eq.Id, m.Id, start, start.AddHours(2));
        await _service.ReturnCheckoutAsync(checkout.Id);

        await Assert.ThrowsAsync<CheckoutConflictException>(() =>
            _service.ReturnCheckoutAsync(checkout.Id));
    }

    [Fact]
    public async Task GetOverdue_ReturnsOnlyPastDueActiveCheckouts()
    {
        var (eq, m) = SeedOne();
        var past = DateTime.UtcNow.AddDays(-2);
        await _service.CreateCheckoutAsync(eq.Id, m.Id, past, past.AddHours(1));

        var overdue = await _service.GetOverdueAsync();

        Assert.Single(overdue);
    }

    [Fact]
    public async Task CreateCheckout_Throws_WhenDueBeforeCheckout()
    {
        var (eq, m) = SeedOne();
        var start = DateTime.UtcNow;

        await Assert.ThrowsAsync<CheckoutConflictException>(() =>
            _service.CreateCheckoutAsync(eq.Id, m.Id, start, start.AddHours(-1)));
    }
}
