using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.API.Contracts;
using LabDesk.Application.Tickets;
using LabDesk.Infrastructure.Auth;
using LabDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LabDesk.Tests.Support;

internal sealed record TokenPairResponse(string AccessToken, string RefreshToken, DateTime RefreshExpiresAtUtc);

internal sealed class IdentityApiTestHost : IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ApiFactory _apiFactory;
    private readonly WebApplicationFactory<Program> _webFactory;

    static IdentityApiTestHost()
    {
        Environment.SetEnvironmentVariable(
            "JwtSettings__Secret", "test-only-jwt-secret-with-at-least-thirty-two-bytes");
    }

    private IdentityApiTestHost(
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

    public static async Task<IdentityApiTestHost> CreateAsync()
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

        return new IdentityApiTestHost(connection, apiFactory, webFactory, client);
    }

    public async Task<Guid> CreateIdentityUserAsync(string email, string password, string fullName, string role)
    {
        using var scope = Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            FullName = fullName,
            IsActive = true,
            EmailConfirmed = true
        };

        var createResult = await userManager.CreateAsync(user, password);
        createResult.Succeeded.Should().BeTrue();
        var roleResult = await userManager.AddToRoleAsync(user, role);
        roleResult.Succeeded.Should().BeTrue();
        return user.Id;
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

    public async Task AuthenticateAsync(string email, string password)
    {
        var tokens = await LoginForTokensAsync(email, password);
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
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
