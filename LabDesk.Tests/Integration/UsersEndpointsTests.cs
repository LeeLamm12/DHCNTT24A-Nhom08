using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.API.Contracts;
using LabDesk.Application.Abstractions;
using LabDesk.Application.Common;
using LabDesk.Domain.Entities;
using LabDesk.Tests.Support;

namespace LabDesk.Tests.Integration;

public sealed class UsersEndpointsTests
{
    [Fact]
    public async Task List_WithoutToken_ReturnsUnauthorized()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();

        using var response = await host.Client.GetAsync("/api/users");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task List_WithStudentToken_ReturnsForbidden()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var email = "student@example.com";
        var password = IdentityApiTestHost.NewPassword();
        using var registered = await host.RegisterAsync(email, password, "Student User");
        registered.StatusCode.Should().Be(HttpStatusCode.Created);
        await host.AuthenticateAsync(email, password);

        using var response = await host.Client.GetAsync("/api/users");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(Roles.Lecturer)]
    [InlineData(Roles.Technician)]
    public async Task Create_LecturerOrTechnician_ReturnsCreatedAndUserCanLogin(string role)
    {
        await using var host = await CreateAuthenticatedAdminHostAsync();
        var email = $"{role.ToLowerInvariant()}@example.com";
        var password = IdentityApiTestHost.NewPassword();
        var request = new CreateUserRequest
        {
            Email = email,
            Password = password,
            FullName = $"{role} User",
            Role = role
        };

        using var createResponse = await host.Client.PostAsJsonAsync("/api/users", request);

        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await createResponse.Content.ReadFromJsonAsync<UserSummary>();
        created.Should().NotBeNull();
        created!.Id.Should().NotBeEmpty();
        created.Email.Should().Be(email);
        created.Role.Should().Be(role);
        created.IsActive.Should().BeTrue();

        using var loginResponse = await host.LoginAsync(email, password);
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(Roles.Admin)]
    [InlineData(Roles.Student)]
    public async Task Create_DisallowedRole_ReturnsBadRequest(string role)
    {
        await using var host = await CreateAuthenticatedAdminHostAsync();
        var request = new CreateUserRequest
        {
            Email = $"disallowed-{role.ToLowerInvariant()}@example.com",
            Password = IdentityApiTestHost.NewPassword(),
            FullName = "Disallowed Role User",
            Role = role
        };

        using var response = await host.Client.PostAsJsonAsync("/api/users", request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Create_DuplicateEmail_ReturnsConflict()
    {
        await using var host = await CreateAuthenticatedAdminHostAsync();
        var email = "duplicate-tech@example.com";
        using var first = await host.Client.PostAsJsonAsync("/api/users", new CreateUserRequest
        {
            Email = email,
            Password = IdentityApiTestHost.NewPassword(),
            FullName = "First Technician",
            Role = Roles.Technician
        });
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        using var second = await host.Client.PostAsJsonAsync("/api/users", new CreateUserRequest
        {
            Email = email,
            Password = IdentityApiTestHost.NewPassword(),
            FullName = "Second Technician",
            Role = Roles.Technician
        });

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task List_FilterByTechnicianWithPageSizeOne_ReturnsOnlyTechnicianAndAccurateTotalCount()
    {
        await using var host = await CreateAuthenticatedAdminHostAsync();
        await host.CreateIdentityUserAsync("tech1@example.com", IdentityApiTestHost.NewPassword(), "Tech One", Roles.Technician);
        await host.CreateIdentityUserAsync("tech2@example.com", IdentityApiTestHost.NewPassword(), "Tech Two", Roles.Technician);
        await host.CreateIdentityUserAsync("lecturer@example.com", IdentityApiTestHost.NewPassword(), "Lecturer One", Roles.Lecturer);

        using var response = await host.Client.GetAsync("/api/users?role=Technician&pageSize=1");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<PagedResult<UserSummary>>();
        page.Should().NotBeNull();
        page!.Items.Should().HaveCount(1);
        page.Items[0].Role.Should().Be(Roles.Technician);
        page.PageSize.Should().Be(1);
        page.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task SetActive_DeactivateThenReactivate_BlocksThenRestoresLogin()
    {
        await using var host = await CreateAuthenticatedAdminHostAsync();
        var email = "toggle@example.com";
        var password = IdentityApiTestHost.NewPassword();
        var userId = await host.CreateIdentityUserAsync(email, password, "Toggle User", Roles.Technician);

        using var deactivateResponse = await host.Client.PatchAsJsonAsync(
            $"/api/users/{userId}",
            new UpdateUserStatusRequest { IsActive = false });
        deactivateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var deactivated = await deactivateResponse.Content.ReadFromJsonAsync<UserSummary>();
        deactivated.Should().NotBeNull();
        deactivated!.IsActive.Should().BeFalse();

        using var blockedLogin = await host.LoginAsync(email, password);
        blockedLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var reactivateResponse = await host.Client.PatchAsJsonAsync(
            $"/api/users/{userId}",
            new UpdateUserStatusRequest { IsActive = true });
        reactivateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var reactivated = await reactivateResponse.Content.ReadFromJsonAsync<UserSummary>();
        reactivated.Should().NotBeNull();
        reactivated!.IsActive.Should().BeTrue();

        using var restoredLogin = await host.LoginAsync(email, password);
        restoredLogin.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SetActive_LockThenUnlock_RevokesOldRefreshToken()
    {
        await using var host = await CreateAuthenticatedAdminHostAsync();
        var email = "revoke-on-lock@example.com";
        var password = IdentityApiTestHost.NewPassword();
        var userId = await host.CreateIdentityUserAsync(email, password, "Lock Token User", Roles.Technician);
        var tokens = await host.LoginForTokensAsync(email, password);

        using var lockResponse = await host.Client.PatchAsJsonAsync(
            $"/api/users/{userId}",
            new UpdateUserStatusRequest { IsActive = false });
        lockResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using var unlockResponse = await host.Client.PatchAsJsonAsync(
            $"/api/users/{userId}",
            new UpdateUserStatusRequest { IsActive = true });
        unlockResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using var refreshResponse = await host.RefreshAsync(tokens.RefreshToken);
        refreshResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SetActive_NonExistentUserId_ReturnsNotFound()
    {
        await using var host = await CreateAuthenticatedAdminHostAsync();

        using var response = await host.Client.PatchAsJsonAsync(
            $"/api/users/{Guid.NewGuid()}",
            new UpdateUserStatusRequest { IsActive = false });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static async Task<IdentityApiTestHost> CreateAuthenticatedAdminHostAsync()
    {
        var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        const string adminEmail = "admin@example.com";
        var adminPassword = IdentityApiTestHost.NewPassword();
        await host.CreateIdentityUserAsync(adminEmail, adminPassword, "System Admin", Roles.Admin);
        await host.AuthenticateAsync(adminEmail, adminPassword);
        return host;
    }
}
