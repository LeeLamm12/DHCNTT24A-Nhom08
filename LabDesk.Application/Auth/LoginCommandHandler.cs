using System.Security.Cryptography;
using LabDesk.Application.Abstractions;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Auth;

public sealed record LoginCommand(string Email, string Password);

public sealed class LoginCommandHandler(
    IIdentityService identity,
    IJwtTokenService jwtTokenService,
    IRefreshTokenStore refreshTokenStore,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);

    public async Task<AuthTokenPair?> HandleAsync(LoginCommand command, CancellationToken cancellationToken = default)
    {
        var user = await identity.FindByEmailAsync(command.Email, cancellationToken).ConfigureAwait(false);
        if (user is null || !await identity.CheckPasswordAsync(user.Id, command.Password, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return await CreateSessionAsync(user, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<AuthTokenPair> CreateSessionAsync(AuthUser user, CancellationToken cancellationToken)
    {
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var expiresAtUtc = nowUtc.Add(RefreshTokenLifetime);
        var refreshToken = CreateOpaqueToken();
        var tokenHash = RefreshTokenHash.Compute(refreshToken);

        await refreshTokenStore.AddAsync(new RefreshTokenRecord(Guid.NewGuid(), user.Id, tokenHash,
            nowUtc, expiresAtUtc, null, null), cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new AuthTokenPair(jwtTokenService.CreateAccessToken(user), refreshToken, expiresAtUtc);
    }

    internal static string CreateOpaqueToken()
    {
        var tokenBytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(tokenBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
