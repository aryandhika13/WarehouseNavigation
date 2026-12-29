using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Shared.DTOs;

public sealed record LoginRequestDto(string Username, string Password);

public sealed record LoginResponseDto(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    Guid UserId,
    string Username,
    string FullName,
    UserRole Role,
    Guid? DefaultWarehouseId);