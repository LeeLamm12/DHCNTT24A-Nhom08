using LabDesk.Application.Abstractions;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Users;

public sealed record SetUserActiveCommand(Guid UserId, bool IsActive);

public sealed class SetUserActiveCommandHandler(
    IUserDirectory users,
    IRefreshTokenStore refreshTokenStore,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<UserSummary?> HandleAsync(
        SetUserActiveCommand command,
        CancellationToken cancellationToken = default)
    {
        var user = await users.SetActiveAsync(command.UserId, command.IsActive, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            return null;
        }

        if (!command.IsActive)
        {
            await refreshTokenStore.RevokeAllAsync(command.UserId, clock.GetUtcNow().UtcDateTime, cancellationToken)
                .ConfigureAwait(false);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return user;
    }
}
