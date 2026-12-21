using LabDesk.Application.Abstractions;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Auth;

public sealed record RefreshCommand(string RefreshToken);

public sealed class RefreshCommandHandler(
    IIdentityService identity,
    IJwtTokenService jwtTokenService,
    IRefreshTokenStore refreshTokenStore,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);

    public async Task<AuthTokenPair?> HandleAsync(RefreshCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return null;
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var tokenHash = RefreshTokenHash.Compute(command.RefreshToken);
        var current = await refreshTokenStore.FindByHashAsync(tokenHash, cancellationToken).ConfigureAwait(false);
        if (current is null)
        {
            return null;
        }

        if (current.RevokedAtUtc is not null)
        {
            await refreshTokenStore.RevokeAllAsync(current.UserId, nowUtc, cancellationToken).ConfigureAwait(false);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        if (current.ExpiresAtUtc <= nowUtc)
        {
            await refreshTokenStore.RevokeAsync(tokenHash, nowUtc, null, cancellationToken).ConfigureAwait(false);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        var user = await identity.FindByIdAsync(current.UserId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return null;
        }

        var role = await identity.GetRoleAsync(user.Id, cancellationToken).ConfigureAwait(false);
        if (role is null)
        {
            return null;
        }

        var authenticatedUser = user with { Role = role };
        var newRefreshToken = LoginCommandHandler.CreateOpaqueToken();
        var newTokenHash = RefreshTokenHash.Compute(newRefreshToken);
        var expiresAtUtc = nowUtc.Add(RefreshTokenLifetime);

        await refreshTokenStore.RevokeAsync(tokenHash, nowUtc, newTokenHash, cancellationToken).ConfigureAwait(false);
        await refreshTokenStore.AddAsync(new RefreshTokenRecord(Guid.NewGuid(), user.Id, newTokenHash,
            nowUtc, expiresAtUtc, null, null), cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new AuthTokenPair(jwtTokenService.CreateAccessToken(authenticatedUser), newRefreshToken, expiresAtUtc);
    }
}
