using PatchbayApi.Models;

namespace PatchbayApi.Dtos;

public record EquipmentCreateDto(string Name, EquipmentCategory Category, bool IsFragile, string? ConditionNotes);

public record EquipmentResponseDto(int Id, string Name, EquipmentCategory Category, bool IsFragile, string? ConditionNotes);

public record EquipmentAvailabilityDto(
    int Id,
    string Name,
    EquipmentCategory Category,
    bool IsFragile,
    string? ConditionNotes,
    bool IsAvailable,
    DateTime? BusyUntilUtc);
