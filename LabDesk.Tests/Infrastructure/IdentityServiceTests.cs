using FluentAssertions;
using LabDesk.Application.Common;
using LabDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabDesk.Tests.Infrastructure;

public sealed class IdentityServiceTests
{
    [Fact]
    public async Task CreateUser_ValidInput_FindByEmailFindByIdAndGetRoleReturnExpectedUser()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync();
        var password = AuthSqliteTestHost.NewPassword();

        var created = await host.IdentityService.CreateUserAsync("student@example.com", password, "  Nguyen Van A  ", Roles.Student);

        created.Email.Should().Be("student@example.com");
        created.Role.Should().Be(Roles.Student);
        (await host.IdentityService.EmailExistsAsync("student@example.com")).Should().BeTrue();
        (await host.IdentityService.FindByEmailAsync("student@example.com")).Should().Be(created);
        (await host.IdentityService.FindByIdAsync(created.Id)).Should().Be(created);
        (await host.IdentityService.GetRoleAsync(created.Id)).Should().Be(Roles.Student);
        (await host.IdentityService.CheckPasswordAsync(created.Id, password)).Should().BeTrue();
    }

    [Fact]
    public async Task CreateUser_DuplicateEmail_ThrowsConflictException()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync();
        var password = AuthSqliteTestHost.NewPassword();
        await host.IdentityService.CreateUserAsync("dup@example.com", password, "First User", Roles.Student);

        var act = () => host.IdentityService.CreateUserAsync("dup@example.com", AuthSqliteTestHost.NewPassword(), "Second User", Roles.Student);

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task CreateUser_MissingRole_ThrowsAndDeletesCreatedUser()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(seedRoles: false);

        var act = () => host.IdentityService.CreateUserAsync("orphan@example.com", AuthSqliteTestHost.NewPassword(), "Orphan User", Roles.Student);

        await act.Should().ThrowAsync<InvalidOperationException>();
        (await host.DbContext.Users.AsNoTracking().AnyAsync(user => user.Email == "orphan@example.com")).Should().BeFalse();
    }

    [Fact]
    public async Task FindAndCheckPassword_InactiveUser_ReturnsNullAndFalse()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync();
        var password = AuthSqliteTestHost.NewPassword();
        var created = await host.IdentityService.CreateUserAsync("inactive@example.com", password, "Locked User", Roles.Student);

        var appUser = await host.UserManager.FindByIdAsync(created.Id.ToString());
        appUser!.IsActive = false;
        await host.UserManager.UpdateAsync(appUser);

        (await host.IdentityService.EmailExistsAsync("inactive@example.com")).Should().BeTrue();
        (await host.IdentityService.FindByEmailAsync("inactive@example.com")).Should().BeNull();
        (await host.IdentityService.FindByIdAsync(created.Id)).Should().BeNull();
        (await host.IdentityService.GetRoleAsync(created.Id)).Should().BeNull();
        (await host.IdentityService.CheckPasswordAsync(created.Id, password)).Should().BeFalse();
    }

    [Fact]
    public async Task FindAndCheckPassword_ActiveLockout_ReturnsNullAndFalse()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync();
        var password = AuthSqliteTestHost.NewPassword();
        var created = await host.IdentityService.CreateUserAsync("locked@example.com", password, "Temp Locked", Roles.Student);

        var appUser = await host.UserManager.FindByIdAsync(created.Id.ToString());
        appUser!.LockoutEnabled = true;
        appUser.LockoutEnd = host.Clock.GetUtcNow().AddHours(1);
        await host.UserManager.UpdateAsync(appUser);

        (await host.IdentityService.FindByEmailAsync("locked@example.com")).Should().BeNull();
        (await host.IdentityService.FindByIdAsync(created.Id)).Should().BeNull();
        (await host.IdentityService.GetRoleAsync(created.Id)).Should().BeNull();
        (await host.IdentityService.CheckPasswordAsync(created.Id, password)).Should().BeFalse();
    }

    [Fact]
    public async Task CheckPassword_WrongPassword_ReturnsFalse()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync();
        var created = await host.IdentityService.CreateUserAsync("user@example.com", AuthSqliteTestHost.NewPassword(), "Normal User", Roles.Student);

        var result = await host.IdentityService.CheckPasswordAsync(created.Id, AuthSqliteTestHost.NewPassword());

        result.Should().BeFalse();
    }
}
