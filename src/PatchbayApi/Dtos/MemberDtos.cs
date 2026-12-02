using PatchbayApi.Models;

namespace PatchbayApi.Dtos;

public record MemberResponseDto(int Id, string Name, MemberRole Role, int MaxConcurrentCheckouts);
