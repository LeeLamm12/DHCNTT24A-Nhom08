using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.API.Contracts;
using LabDesk.Application.Auth;
using LabDesk.Application.Common;
using LabDesk.Domain.Entities;
using LabDesk.Infrastructure.Persistence;
using LabDesk.Tests.Support;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LabDesk.Tests.Integration;

public sealed class AuthEndpointsTests
{
    static AuthEndpointsTests()
    {
        Environment.SetEnvironmentVariable(
            "JwtSettings__Secret", "test-only-jwt-secret-with-at-least-thirty-two-bytes");
    }

    [Fact]
    public async Task Register_ValidRequest_ReturnsCreatedWithStudentRole()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        var request = new RegisterRequest
        {
            Email = "student@example.com",
            Password = IdentityApiTestHost.NewPassword(),
            FullName = "Nguyen Van A"
        };

        using var response = await host.Client.PostAsJsonAsync("/api/auth/register", request);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<RegisterResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().NotBeEmpty();
        body.Email.Should().Be(request.Email);
        body.Role.Should().Be(Roles.Student);
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsConflict()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        var email = "duplicate@example.com";
        using var first = await host.RegisterAsync(email, IdentityApiTestHost.NewPassword(), "First User");
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        using var second = await host.RegisterAsync(email, IdentityApiTestHost.NewPassword(), "Second User");

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task RegisterHandler_EmailOfExistingAdmin_RejectsAndDoesNotChangeAdminRole()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        const string email = "existing-admin@example.com";
        await host.CreateIdentityUserAsync(email, IdentityApiTestHost.NewPassword(), "Existing Admin", Roles.Admin);

        using var registrationScope = host.Services.CreateScope();
        var handler = registrationScope.ServiceProvider.GetRequiredService<RegisterCommandHandler>();
        var act = () => handler.HandleAsync(new RegisterCommand(
            email, IdentityApiTestHost.NewPassword(), "Attacker"));
        await act.Should().ThrowAsync<ConflictException>();
        using var verifyScope = host.Services.CreateScope();
        var verifier = verifyScope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        (await verifier.Users.CountAsync(user => user.Email == email)).Should().Be(1);
        var existing = await verifier.FindByEmailAsync(email);
        existing.Should().NotBeNull();
        (await verifier.IsInRoleAsync(existing!, Roles.Admin)).Should().BeTrue();
    }

    [Fact]
    public async Task Register_WeakPassword_ReturnsBadRequest()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();

        using var response = await host.RegisterAsync("weak@example.com", "abcdefgh", "Weak Password User");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsOkWithTokenPair()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        var email = "login-ok@example.com";
        var password = IdentityApiTestHost.NewPassword();
        using var registered = await host.RegisterAsync(email, password, "Valid User");
        registered.StatusCode.Should().Be(HttpStatusCode.Created);

        using var response = await host.LoginAsync(email, password);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var tokens = await response.Content.ReadFromJsonAsync<TokenPairResponse>();
        tokens.Should().NotBeNull();
        tokens!.AccessToken.Should().NotBeNullOrWhiteSpace();
        tokens.RefreshToken.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsUnauthorized()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        var email = "wrong-pass@example.com";
        using var registered = await host.RegisterAsync(email, IdentityApiTestHost.NewPassword(), "User Name");
        registered.StatusCode.Should().Be(HttpStatusCode.Created);

        using var response = await host.LoginAsync(email, IdentityApiTestHost.NewPassword());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetLabs_WithAccessTokenFromLogin_ReturnsOk()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var email = "labs-access@example.com";
        var password = IdentityApiTestHost.NewPassword();
        using var registered = await host.RegisterAsync(email, password, "Lab Reader");
        registered.StatusCode.Should().Be(HttpStatusCode.Created);

        var tokens = await host.LoginForTokensAsync(email, password);
        host.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

        using var response = await host.Client.GetAsync("/api/labs");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Refresh_ValidThenReusedOldToken_RotatesAndRevokesAllTokens()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        var email = "rotate@example.com";
        var password = IdentityApiTestHost.NewPassword();
        using var registered = await host.RegisterAsync(email, password, "Rotate User");
        registered.StatusCode.Should().Be(HttpStatusCode.Created);
        var initial = await host.LoginForTokensAsync(email, password);

        using var rotatedResponse = await host.RefreshAsync(initial.RefreshToken);
        rotatedResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotated = await rotatedResponse.Content.ReadFromJsonAsync<TokenPairResponse>();
        rotated.Should().NotBeNull();
        rotated!.RefreshToken.Should().NotBe(initial.RefreshToken);

        using var reuseOldResponse = await host.RefreshAsync(initial.RefreshToken);
        reuseOldResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var useNewAfterReuseResponse = await host.RefreshAsync(rotated.RefreshToken);
        useNewAfterReuseResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_ValidRefreshToken_ReturnsNoContentAndRevokesToken()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        var email = "logout@example.com";
        var password = IdentityApiTestHost.NewPassword();
        using var registered = await host.RegisterAsync(email, password, "Logout User");
        registered.StatusCode.Should().Be(HttpStatusCode.Created);
        var tokens = await host.LoginForTokensAsync(email, password);

        using var logoutResponse = await host.Client.PostAsJsonAsync(
            "/api/auth/logout",
            new LogoutRequest { RefreshToken = tokens.RefreshToken });
        logoutResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var refreshResponse = await host.RefreshAsync(tokens.RefreshToken);
        refreshResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task LoginAndRefresh_InactiveUser_BothReturnUnauthorized()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        var email = "inactive@example.com";
        var password = IdentityApiTestHost.NewPassword();
        using var registered = await host.RegisterAsync(email, password, "Inactive User");
        registered.StatusCode.Should().Be(HttpStatusCode.Created);
        var tokens = await host.LoginForTokensAsync(email, password);

        using (var scope = host.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.FindByEmailAsync(email);
            user.Should().NotBeNull();
            user!.IsActive = false;
            var updateResult = await userManager.UpdateAsync(user);
            updateResult.Succeeded.Should().BeTrue();
        }

        using var loginResponse = await host.LoginAsync(email, password);
        using var refreshResponse = await host.RefreshAsync(tokens.RefreshToken);

        loginResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        refreshResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_EleventhRequestWithinOneMinute_ReturnsTooManyRequests()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        var email = "ratelimit@example.com";
        var password = IdentityApiTestHost.NewPassword();

        for (var i = 0; i < 10; i++)
        {
            using var attempt = await host.LoginAsync(email, password);
            attempt.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using var eleventh = await host.LoginAsync(email, password);

        eleventh.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    private sealed record RegisterResponse(Guid Id, string Email, string Role);
}
