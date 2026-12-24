using LabDesk.Application.Abstractions;
using LabDesk.Application.Common;
using LabDesk.Domain.Entities;

namespace LabDesk.Tests.Support;

public sealed class InMemoryUserDirectory : IUserDirectory
{
    public Task<bool> IsInRoleAsync(Guid userId, string role, CancellationToken cancellationToken = default) =>
        Task.FromResult(role == Roles.Technician);

    public Task<PagedResult<UserSummary>> ListAsync(string? role, PageRequest pageRequest, CancellationToken cancellationToken = default) =>
        Task.FromResult(new PagedResult<UserSummary>([], pageRequest.Page, pageRequest.PageSize, 0));

    public Task<UserSummary> CreateAsync(string email, string password, string fullName, string role, CancellationToken cancellationToken = default) =>
        Task.FromResult(new UserSummary(Guid.NewGuid(), email, fullName, role, true));

    public Task<UserSummary?> SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken = default) =>
        Task.FromResult<UserSummary?>(null);
}
