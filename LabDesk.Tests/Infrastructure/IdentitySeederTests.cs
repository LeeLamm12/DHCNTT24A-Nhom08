using FluentAssertions;
using LabDesk.Domain.Entities;
using LabDesk.Infrastructure.Auth;
using LabDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LabDesk.Tests.Infrastructure;

public sealed class IdentitySeederTests
{
    [Fact]
    public async Task SeedAsync_FreshDatabase_CreatesAllFourRoles()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(seedRoles: false);
        var configuration = BuildConfiguration(new Dictionary<string, string?>());

        await IdentitySeeder.SeedAsync(host.Services, configuration, isDevelopment: false);

        var roles = await host.RoleManager.Roles.AsNoTracking().Select(role => role.Name).ToListAsync();
        roles.Should().BeEquivalentTo([Roles.Student, Roles.Lecturer, Roles.Technician, Roles.Admin]);
        (await host.DbContext.Users.AsNoTracking().CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task SeedAsync_CalledTwiceInDevelopmentWithConfig_DoesNotDuplicateRolesOrAdmin()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(seedRoles: false);
        var adminEmail = "admin@labdesk.local";
        var adminPassword = AuthSqliteTestHost.NewPassword();
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            [IdentitySeeder.AdminEmailConfigKey] = adminEmail,
            [IdentitySeeder.AdminPasswordConfigKey] = adminPassword
        });

        await IdentitySeeder.SeedAsync(host.Services, configuration, isDevelopment: true);
        await IdentitySeeder.SeedAsync(host.Services, configuration, isDevelopment: true);

        var roles = await host.RoleManager.Roles.AsNoTracking().Select(role => role.Name).ToListAsync();
        roles.Should().HaveCount(4);
        roles.Should().BeEquivalentTo([Roles.Student, Roles.Lecturer, Roles.Technician, Roles.Admin]);

        var users = await host.DbContext.Users.AsNoTracking().ToListAsync();
        users.Should().ContainSingle(user => user.Email == adminEmail);

        var adminUser = await host.UserManager.FindByEmailAsync(adminEmail);
        adminUser.Should().NotBeNull();
        (await host.UserManager.IsInRoleAsync(adminUser!, Roles.Admin)).Should().BeTrue();
        (await host.UserManager.CheckPasswordAsync(adminUser!, adminPassword)).Should().BeTrue();
    }

    [Fact]
    public async Task SeedAsync_MissingAdminConfigInDevelopment_SkipsAdminAndLogsWarning()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(seedRoles: false);
        using var logProvider = new CapturingLoggerProvider();
        host.Services.GetRequiredService<ILoggerFactory>().AddProvider(logProvider);
        var configuration = BuildConfiguration(new Dictionary<string, string?>());

        await IdentitySeeder.SeedAsync(host.Services, configuration, isDevelopment: true);

        var roles = await host.RoleManager.Roles.AsNoTracking().Select(role => role.Name).ToListAsync();
        roles.Should().BeEquivalentTo([Roles.Student, Roles.Lecturer, Roles.Technician, Roles.Admin]);
        (await host.DbContext.Users.AsNoTracking().CountAsync()).Should().Be(0);
        logProvider.Entries.Should().Contain(entry =>
            entry.Level == LogLevel.Warning &&
            entry.Message.Contains(IdentitySeeder.AdminEmailConfigKey, StringComparison.Ordinal) &&
            entry.Message.Contains(IdentitySeeder.AdminPasswordConfigKey, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SeedAsync_PartialAdminConfigInDevelopment_SkipsAdminAndLogsWarning()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(seedRoles: false);
        using var logProvider = new CapturingLoggerProvider();
        host.Services.GetRequiredService<ILoggerFactory>().AddProvider(logProvider);
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            [IdentitySeeder.AdminEmailConfigKey] = "admin@labdesk.local"
        });

        await IdentitySeeder.SeedAsync(host.Services, configuration, isDevelopment: true);

        (await host.DbContext.Users.AsNoTracking().CountAsync()).Should().Be(0);
        logProvider.Entries.Should().Contain(entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task SeedAsync_NonDevelopmentWithConfig_DoesNotCreateAdmin()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(seedRoles: false);
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            [IdentitySeeder.AdminEmailConfigKey] = "admin@labdesk.local",
            [IdentitySeeder.AdminPasswordConfigKey] = AuthSqliteTestHost.NewPassword()
        });

        await IdentitySeeder.SeedAsync(host.Services, configuration, isDevelopment: false);

        var roles = await host.RoleManager.Roles.AsNoTracking().Select(role => role.Name).ToListAsync();
        roles.Should().BeEquivalentTo([Roles.Student, Roles.Lecturer, Roles.Technician, Roles.Admin]);
        (await host.DbContext.Users.AsNoTracking().CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task SeedAsync_NonDevelopmentWithEnableAdminTrueAndConfig_CreatesAdmin()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(seedRoles: false);
        const string adminEmail = "admin@labdesk.local";
        var adminPassword = AuthSqliteTestHost.NewPassword();
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            [IdentitySeeder.EnableAdminConfigKey] = "true",
            [IdentitySeeder.AdminEmailConfigKey] = adminEmail,
            [IdentitySeeder.AdminPasswordConfigKey] = adminPassword
        });

        await IdentitySeeder.SeedAsync(host.Services, configuration, isDevelopment: false);

        var roles = await host.RoleManager.Roles.AsNoTracking().Select(role => role.Name).ToListAsync();
        roles.Should().BeEquivalentTo([Roles.Student, Roles.Lecturer, Roles.Technician, Roles.Admin]);
        var adminUser = await host.UserManager.FindByEmailAsync(adminEmail);
        adminUser.Should().NotBeNull();
        (await host.UserManager.IsInRoleAsync(adminUser!, Roles.Admin)).Should().BeTrue();
        (await host.UserManager.CheckPasswordAsync(adminUser!, adminPassword)).Should().BeTrue();
    }

    [Fact]
    public async Task SeedAsync_ExistingNonAdminUser_IsNotPromoted()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(seedRoles: false);
        const string email = "admin@labdesk.local";
        var password = AuthSqliteTestHost.NewPassword();
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            FullName = "Existing User",
            IsActive = true
        };
        (await host.UserManager.CreateAsync(user, password)).Succeeded.Should().BeTrue();
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            [IdentitySeeder.AdminEmailConfigKey] = email,
            [IdentitySeeder.AdminPasswordConfigKey] = password
        });

        await IdentitySeeder.SeedAsync(host.Services, configuration, isDevelopment: true);

        (await host.UserManager.IsInRoleAsync(user, Roles.Admin)).Should().BeFalse();
    }

    private static IConfiguration BuildConfiguration(IDictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Entries);

        public void Dispose() { }
    }

    private sealed class CapturingLogger(List<(LogLevel Level, string Message)> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            entries.Add((logLevel, formatter(state, exception)));
    }
}
