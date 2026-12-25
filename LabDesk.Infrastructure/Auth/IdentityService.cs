using LabDesk.Application.Abstractions;
using LabDesk.Application.Auth;
using LabDesk.Application.Common;
using LabDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace LabDesk.Infrastructure.Auth;

public sealed class IdentityService(UserManager<AppUser> userManager, TimeProvider clock) : IIdentityService
{
    public async Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        return await userManager.FindByEmailAsync(email).ConfigureAwait(false) is not null;
    }

    public async Task<AuthUser> CreateUserAsync(
        string email,
        string password,
        string fullName,
        string role,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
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

        try
        {
            var roleResult = await userManager.AddToRoleAsync(user, role).ConfigureAwait(false);
            if (!roleResult.Succeeded)
            {
                await userManager.DeleteAsync(user).ConfigureAwait(false);
                ThrowIdentityFailure(roleResult);
            }
        }
        catch (InvalidOperationException)
        {
            await userManager.DeleteAsync(user).ConfigureAwait(false);
            throw;
        }

        return new AuthUser(user.Id, user.Email ?? email, role);
    }

    public async Task<AuthUser?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        var user = await userManager.FindByEmailAsync(email).ConfigureAwait(false);
        if (user is null || IsBlocked(user))
        {
            return null;
        }

        var roles = await userManager.GetRolesAsync(user).ConfigureAwait(false);
        return new AuthUser(user.Id, user.Email ?? string.Empty, roles.FirstOrDefault() ?? string.Empty);
    }

    public async Task<AuthUser?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByIdAsync(userId.ToString()).ConfigureAwait(false);
        if (user is null || IsBlocked(user))
        {
            return null;
        }

        var roles = await userManager.GetRolesAsync(user).ConfigureAwait(false);
        return new AuthUser(user.Id, user.Email ?? string.Empty, roles.FirstOrDefault() ?? string.Empty);
    }

    public async Task<bool> CheckPasswordAsync(
        Guid userId,
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrEmpty(password))
        {
            return false;
        }

        var user = await userManager.FindByIdAsync(userId.ToString()).ConfigureAwait(false);
        if (user is null || IsBlocked(user))
        {
            return false;
        }

        return await userManager.CheckPasswordAsync(user, password).ConfigureAwait(false);
    }

    public async Task<string?> GetRoleAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByIdAsync(userId.ToString()).ConfigureAwait(false);
        if (user is null || IsBlocked(user))
        {
            return null;
        }

        var roles = await userManager.GetRolesAsync(user).ConfigureAwait(false);
        return roles.FirstOrDefault();
    }

    private bool IsBlocked(AppUser user) =>
        !user.IsActive || (user.LockoutEnd.HasValue && user.LockoutEnd.Value > clock.GetUtcNow());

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
