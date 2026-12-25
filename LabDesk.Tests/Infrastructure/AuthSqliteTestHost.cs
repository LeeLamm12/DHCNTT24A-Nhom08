using LabDesk.Application;
using LabDesk.Application.Abstractions;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using LabDesk.Infrastructure.Auth;
using LabDesk.Infrastructure.Persistence;
using LabDesk.Tests.Support;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LabDesk.Tests.Infrastructure;

internal sealed class AuthSqliteTestHost : IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    private AuthSqliteTestHost(SqliteConnection connection, ServiceProvider provider, IServiceScope scope, ManualClock clock)
    {
        _connection = connection;
        _provider = provider;
        _scope = scope;
        Clock = clock;
    }

    public ManualClock Clock { get; }
    public IServiceProvider Services => _scope.ServiceProvider;
    public AppDbContext DbContext => Services.GetRequiredService<AppDbContext>();
    public IUnitOfWork UnitOfWork => Services.GetRequiredService<IUnitOfWork>();
    public IIdentityService IdentityService => Services.GetRequiredService<IIdentityService>();
    public IRefreshTokenStore RefreshTokenStore => Services.GetRequiredService<IRefreshTokenStore>();
    public UserManager<AppUser> UserManager => Services.GetRequiredService<UserManager<AppUser>>();
    public RoleManager<IdentityRole<Guid>> RoleManager => Services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

    public static async Task<AuthSqliteTestHost> CreateAsync(DateTime? initialUtc = null, bool seedRoles = true)
    {
        var startUtc = initialUtc ?? new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
        var clock = new ManualClock(new DateTimeOffset(startUtc, TimeSpan.Zero));
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddIdentityCore<AppUser>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddScoped<IPasswordHasher<AppUser>, Argon2PasswordHasher>();
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<IRefreshTokenStore, RefreshTokenStore>();
        services.AddApplication();
        services.AddOptions<JwtSettings>().Configure(settings =>
        {
            settings.Issuer = "LabDesk.Tests";
            settings.Audience = "LabDesk.Tests";
            settings.Secret = Convert.ToBase64String(Guid.NewGuid().ToByteArray()) +
                              Convert.ToBase64String(Guid.NewGuid().ToByteArray());
            settings.AccessMinutes = 15;
        });
        services.AddSingleton<IJwtTokenService, JwtTokenService>();

        var provider = services.BuildServiceProvider();
        var scope = provider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureCreatedAsync();

        var host = new AuthSqliteTestHost(connection, provider, scope, clock);
        if (seedRoles)
        {
            foreach (var role in new[] { Roles.Student, Roles.Lecturer, Roles.Technician, Roles.Admin })
            {
                var result = await host.RoleManager.CreateAsync(new IdentityRole<Guid>(role));
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
                }
            }
        }

        return host;
    }

    public IServiceScope CreateScope() => _provider.CreateScope();

    public static string NewPassword() => $"Lab{Guid.NewGuid():N}a1!";

    public async ValueTask DisposeAsync()
    {
        _scope.Dispose();
        await _provider.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
