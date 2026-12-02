using PatchbayApi.Models;

namespace PatchbayApi.Services;

/// <summary>One equipment item with whether it is free for a requested window.</summary>
public record EquipmentAvailability(Equipment Equipment, bool IsAvailable, DateTime? BusyUntilUtc);

public interface ICheckoutService
{
    Task<Checkout> CreateCheckoutAsync(int equipmentId, int memberId, DateTime checkedOutAtUtc, DateTime dueAtUtc);
    Task<Checkout> ReturnCheckoutAsync(int checkoutId);
    Task<IReadOnlyList<Checkout>> GetOverdueAsync();
    Task<IReadOnlyList<EquipmentAvailability>> GetAvailabilityAsync(DateTime fromUtc, DateTime toUtc);
}
