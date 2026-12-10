namespace LabDesk.Application.Auth;

public sealed record AuthUser(Guid Id, string Email, string Role);

public sealed record AuthTokenPair(string AccessToken, string RefreshToken, DateTime RefreshExpiresAtUtc);

public sealed record RefreshTokenRecord(
    Guid Id,
    Guid UserId,
    string TokenHash,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc,
    DateTime? RevokedAtUtc,
    string? ReplacedByHash);
