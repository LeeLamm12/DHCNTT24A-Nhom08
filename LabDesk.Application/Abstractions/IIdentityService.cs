using LabDesk.Application.Auth;

namespace LabDesk.Application.Abstractions;

public interface IIdentityService
{
    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default);
    Task<AuthUser> CreateUserAsync(string email, string password, string fullName, string role,
        CancellationToken cancellationToken = default);
    Task<AuthUser?> FindByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<AuthUser?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> CheckPasswordAsync(Guid userId, string password, CancellationToken cancellationToken = default);
    Task<string?> GetRoleAsync(Guid userId, CancellationToken cancellationToken = default);
}
