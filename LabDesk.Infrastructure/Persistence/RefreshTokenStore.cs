using LabDesk.Application.Abstractions;
using LabDesk.Application.Auth;
using Microsoft.EntityFrameworkCore;

namespace LabDesk.Infrastructure.Persistence;

public sealed class RefreshTokenStore(AppDbContext dbContext) : IRefreshTokenStore
{
    public Task AddAsync(RefreshTokenRecord refreshToken, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(refreshToken);

        var entity = RefreshToken.Create(
            refreshToken.UserId,
            refreshToken.TokenHash,
            refreshToken.CreatedAtUtc,
            refreshToken.ExpiresAtUtc);

        if (refreshToken.RevokedAtUtc.HasValue)
        {
            entity.Revoke(refreshToken.RevokedAtUtc.Value, refreshToken.ReplacedByHash);
        }

        dbContext.RefreshTokens.Add(entity);
        return Task.CompletedTask;
    }

    public async Task<RefreshTokenRecord?> FindByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.RefreshTokens
            .FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken)
            .ConfigureAwait(false);

        return entity is null ? null : ToRecord(entity);
    }

    public async Task RevokeAsync(
        string tokenHash,
        DateTime revokedAtUtc,
        string? replacedByHash,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.RefreshTokens
            .FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken)
            .ConfigureAwait(false);

        entity?.Revoke(revokedAtUtc, replacedByHash);
    }

    public async Task RevokeAllAsync(
        Guid userId,
        DateTime revokedAtUtc,
        CancellationToken cancellationToken = default)
    {
        var tokens = await dbContext.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAtUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var token in tokens)
        {
            token.Revoke(revokedAtUtc);
        }
    }

    private static RefreshTokenRecord ToRecord(RefreshToken entity) =>
        new(
            entity.Id,
            entity.UserId,
            entity.TokenHash,
            entity.CreatedAtUtc,
            entity.ExpiresAtUtc,
            entity.RevokedAtUtc,
            entity.ReplacedByHash);
}
