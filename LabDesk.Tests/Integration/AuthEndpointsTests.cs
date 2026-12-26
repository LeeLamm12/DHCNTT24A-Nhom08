using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.API.Contracts;
using LabDesk.Application.Tickets;
using LabDesk.Domain.Entities;
using LabDesk.Infrastructure.Auth;
using LabDesk.Infrastructure.Persistence;
using LabDesk.Tests.Support;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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
        await using var host = await AuthTestHost.CreateAsync();
        var request = new RegisterRequest
        {
            Email = "student@example.com",
            Password = AuthTestHost.NewPassword(),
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
        await using var host = await AuthTestHost.CreateAsync();
        var email = "duplicate@example.com";
        using var first = await host.RegisterAsync(email, AuthTestHost.NewPassword(), "First User");
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        using var second = await host.RegisterAsync(email, AuthTestHost.NewPassword(), "Second User");

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Register_WeakPassword_ReturnsBadRequest()
    {
        await using var host = await AuthTestHost.CreateAsync();

        using var response = await host.RegisterAsync("weak@example.com", "abcdefgh", "Weak Password User");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsOkWithTokenPair()
    {
        await using var host = await AuthTestHost.CreateAsync();
        var email = "login-ok@example.com";
        var password = AuthTestHost.NewPassword();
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
        await using var host = await AuthTestHost.CreateAsync();
        var email = "wrong-pass@example.com";
        using var registered = await host.RegisterAsync(email, AuthTestHost.NewPassword(), "User Name");
        registered.StatusCode.Should().Be(HttpStatusCode.Created);

        using var response = await host.LoginAsync(email, AuthTestHost.NewPassword());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetLabs_WithAccessTokenFromLogin_ReturnsOk()
    {
        await using var host = await AuthTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var email = "labs-access@example.com";
        var password = AuthTestHost.NewPassword();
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
        await using var host = await AuthTestHost.CreateAsync();
        var email = "rotate@example.com";
        var password = AuthTestHost.NewPassword();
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
        await using var host = await AuthTestHost.CreateAsync();
        var email = "logout@example.com";
        var password = AuthTestHost.NewPassword();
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
        await using var host = await AuthTestHost.CreateAsync();
        var email = "inactive@example.com";
        var password = AuthTestHost.NewPassword();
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
        await using var host = await AuthTestHost.CreateAsync();
        var email = "ratelimit@example.com";
        var password = AuthTestHost.NewPassword();

        for (var i = 0; i < 10; i++)
        {
            using var attempt = await host.LoginAsync(email, password);
            attempt.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using var eleventh = await host.LoginAsync(email, password);

        eleventh.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    private sealed record RegisterResponse(Guid Id, string Email, string Role);

    private sealed record TokenPairResponse(string AccessToken, string RefreshToken, DateTime RefreshExpiresAtUtc);

    private sealed class AuthTestHost : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly ApiFactory _apiFactory;
        private readonly WebApplicationFactory<Program> _webFactory;

        private AuthTestHost(
            SqliteConnection connection,
            ApiFactory apiFactory,
            WebApplicationFactory<Program> webFactory,
            HttpClient client)
        {
            _connection = connection;
            _apiFactory = apiFactory;
            _webFactory = webFactory;
            Client = client;
        }

        public ManualClock Clock => _apiFactory.Clock;
        public IServiceProvider Services => _webFactory.Services;
        public HttpClient Client { get; }

        public static async Task<AuthTestHost> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();

            var apiFactory = new ApiFactory
            {
                ConfigureTestServices = services =>
                {
                    services.RemoveAll<DbContextOptions<AppDbContext>>();
                    services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
                    services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
                    // TODO: remove when the production ISlaPolicy (KH-05) is registered.
                    services.AddSingleton<ISlaPolicy, TestSlaPolicy>();
                }
            };
            var webFactory = apiFactory.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Database:AutoSeed", "false");
                builder.UseSetting("Database:AutoMigrate", "false");
            });

            var client = webFactory.CreateClient();
            using (var scope = webFactory.Services.CreateScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await dbContext.Database.EnsureCreatedAsync();
                var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
                await IdentitySeeder.SeedAsync(scope.ServiceProvider, configuration, isDevelopment: false);
            }

            return new AuthTestHost(connection, apiFactory, webFactory, client);
        }

        public Task<HttpResponseMessage> RegisterAsync(string email, string password, string fullName) =>
            Client.PostAsJsonAsync(
                "/api/auth/register",
                new RegisterRequest { Email = email, Password = password, FullName = fullName });

        public Task<HttpResponseMessage> LoginAsync(string email, string password) =>
            Client.PostAsJsonAsync(
                "/api/auth/login",
                new LoginRequest { Email = email, Password = password });

        public async Task<TokenPairResponse> LoginForTokensAsync(string email, string password)
        {
            using var response = await LoginAsync(email, password);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var tokens = await response.Content.ReadFromJsonAsync<TokenPairResponse>();
            tokens.Should().NotBeNull();
            return tokens!;
        }

        public Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
            Client.PostAsJsonAsync(
                "/api/auth/refresh",
                new RefreshRequest { RefreshToken = refreshToken });

        public static string NewPassword() => $"Lab{Guid.NewGuid():N}a1!";

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _webFactory.DisposeAsync();
            await _apiFactory.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
