using LabDesk.Application.Common;

namespace LabDesk.Application.Abstractions;

public sealed record UserSummary(Guid Id, string Email, string FullName, string Role, bool IsActive);

public interface IUserDirectory
{
    Task<bool> IsInRoleAsync(Guid userId, string role, CancellationToken cancellationToken = default);
    Task<PagedResult<UserSummary>> ListAsync(string? role, PageRequest pageRequest,
        CancellationToken cancellationToken = default);
    Task<UserSummary> CreateAsync(string email, string password, string fullName, string role,
        CancellationToken cancellationToken = default);
    Task<UserSummary?> SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken = default);
}
