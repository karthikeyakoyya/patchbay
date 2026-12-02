using PatchbayApi.Models;

namespace PatchbayApi.Dtos;

public record CheckoutCreateDto(int EquipmentId, int MemberId, DateTime CheckedOutAtUtc, DateTime DueAtUtc);

public record CheckoutResponseDto(
    int Id,
    int EquipmentId,
    string EquipmentName,
    int MemberId,
    string MemberName,
    DateTime CheckedOutAtUtc,
    DateTime DueAtUtc,
    DateTime? ReturnedAtUtc,
    CheckoutStatus Status);

public record ErrorResponseDto(string Message);
