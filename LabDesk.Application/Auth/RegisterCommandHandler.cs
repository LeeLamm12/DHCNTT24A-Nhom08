using LabDesk.Application.Abstractions;
using LabDesk.Application.Common;
using LabDesk.Domain.Entities;

namespace LabDesk.Application.Auth;

public sealed record RegisterCommand(string Email, string Password, string FullName);

public sealed class RegisterCommandHandler(IIdentityService identity)
{
    public async Task<AuthUser> HandleAsync(RegisterCommand command, CancellationToken cancellationToken = default)
    {
        if (await identity.EmailExistsAsync(command.Email, cancellationToken).ConfigureAwait(false))
        {
            throw new ConflictException("Email đã được sử dụng.");
        }

        return await identity.CreateUserAsync(command.Email, command.Password, command.FullName, Roles.Student,
            cancellationToken).ConfigureAwait(false);
    }
}
