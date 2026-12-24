using LabDesk.Application.Abstractions;
using LabDesk.Application.Common;
using LabDesk.Domain.Entities;
using LabDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace LabDesk.Infrastructure.Auth;

public sealed class IdentityUserDirectory(UserManager<AppUser> userManager) : IUserDirectory
{
    public async Task<bool> IsInRoleAsync(
        Guid userId,
        string role,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByIdAsync(userId.ToString()).ConfigureAwait(false);
        return user is not null && await userManager.IsInRoleAsync(user, role).ConfigureAwait(false);
    }

    public async Task<PagedResult<UserSummary>> ListAsync(
        string? role,
        PageRequest pageRequest,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AppUser[] users;
        if (string.IsNullOrWhiteSpace(role))
        {
            users = userManager.Users.OrderBy(user => user.Email).ToArray();
        }
        else
        {
            var roleUsers = await userManager.GetUsersInRoleAsync(role).ConfigureAwait(false);
            users = roleUsers.OrderBy(user => user.Email).ToArray();
        }

        var pageUsers = users.Skip(pageRequest.Skip).Take(pageRequest.PageSize).ToArray();
        var summaries = new List<UserSummary>(pageUsers.Length);
        foreach (var user in pageUsers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var roles = await userManager.GetRolesAsync(user).ConfigureAwait(false);
            summaries.Add(ToSummary(user, roles.FirstOrDefault() ?? string.Empty));
        }

        return new PagedResult<UserSummary>(summaries, pageRequest.Page, pageRequest.PageSize, users.Length);
    }

    public async Task<UserSummary> CreateAsync(
        string email,
        string password,
        string fullName,
        string role,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (role is not (Roles.Lecturer or Roles.Technician))
        {
            throw new BusinessRuleException("Chỉ có thể tạo tài khoản Lecturer hoặc Technician.");
        }

        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            FullName = fullName.Trim(),
            IsActive = true,
            EmailConfirmed = false
        };

        var createResult = await userManager.CreateAsync(user, password).ConfigureAwait(false);
        if (!createResult.Succeeded)
        {
            ThrowIdentityFailure(createResult);
        }

        var roleResult = await userManager.AddToRoleAsync(user, role).ConfigureAwait(false);
        if (!roleResult.Succeeded)
        {
            await userManager.DeleteAsync(user).ConfigureAwait(false);
            ThrowIdentityFailure(roleResult);
        }

        return ToSummary(user, role);
    }

    public async Task<UserSummary?> SetActiveAsync(
        Guid userId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByIdAsync(userId.ToString()).ConfigureAwait(false);
        if (user is null)
        {
            return null;
        }

        user.IsActive = isActive;
        user.LockoutEnabled = !isActive;
        user.LockoutEnd = isActive ? null : DateTimeOffset.MaxValue;
        var updateResult = await userManager.UpdateAsync(user).ConfigureAwait(false);
        if (!updateResult.Succeeded)
        {
            ThrowIdentityFailure(updateResult);
        }

        var roles = await userManager.GetRolesAsync(user).ConfigureAwait(false);
        return ToSummary(user, roles.FirstOrDefault() ?? string.Empty);
    }

    private static UserSummary ToSummary(AppUser user, string role) =>
        new(user.Id, user.Email ?? string.Empty, user.FullName, role, user.IsActive);

    private static void ThrowIdentityFailure(IdentityResult result)
    {
        var errors = result.Errors.ToArray();
        if (errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
        {
            throw new ConflictException("Email đã được sử dụng.");
        }

        throw new BusinessRuleException(string.Join("; ", errors.Select(error => error.Description)));
    }
}
