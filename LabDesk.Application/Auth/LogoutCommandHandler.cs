using LabDesk.Application.Abstractions;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Auth;

public sealed record LogoutCommand(string? RefreshToken);

public sealed class LogoutCommandHandler(
    IRefreshTokenStore refreshTokenStore,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task HandleAsync(LogoutCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return;
        }

        var tokenHash = RefreshTokenHash.Compute(command.RefreshToken);
        var token = await refreshTokenStore.FindByHashAsync(tokenHash, cancellationToken).ConfigureAwait(false);
        if (token is null || token.RevokedAtUtc is not null)
        {
            return;
        }

        await refreshTokenStore.RevokeAsync(tokenHash, clock.GetUtcNow().UtcDateTime, null, cancellationToken)
            .ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
