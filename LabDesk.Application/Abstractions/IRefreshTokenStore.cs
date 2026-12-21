using LabDesk.Application.Auth;

namespace LabDesk.Application.Abstractions;

public interface IRefreshTokenStore
{
    Task AddAsync(RefreshTokenRecord refreshToken, CancellationToken cancellationToken = default);
    Task<RefreshTokenRecord?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task RevokeAsync(string tokenHash, DateTime revokedAtUtc, string? replacedByHash,
        CancellationToken cancellationToken = default);
    Task RevokeAllAsync(Guid userId, DateTime revokedAtUtc, CancellationToken cancellationToken = default);
}
