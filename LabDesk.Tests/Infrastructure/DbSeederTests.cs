using FluentAssertions;
using LabDesk.Domain.Entities;
using LabDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LabDesk.Tests.Infrastructure;

public sealed class DbSeederTests
{
    [Fact]
    public async Task SeedAsync_CalledTwice_CreatesDemoDataOnceAndPreservesExistingPassword()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync();
        const string adminEmail = "admin-existing@labdesk.local";
        var existingPassword = AuthSqliteTestHost.NewPassword();
        var existingAdmin = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = adminEmail,
            Email = adminEmail,
            FullName = "Existing Admin",
            IsActive = true
        };
        (await host.UserManager.CreateAsync(existingAdmin, existingPassword)).Succeeded.Should().BeTrue();
        (await host.UserManager.AddToRoleAsync(existingAdmin, Roles.Admin)).Succeeded.Should().BeTrue();

        var configuration = BuildConfiguration(adminEmail);
        configuration["Seed:AdminPassword"] = existingPassword;
        await DbSeeder.SeedAsync(host.Services, configuration, isDevelopment: true);
        await DbSeeder.SeedAsync(host.Services, configuration, isDevelopment: true);

        (await host.DbContext.Users.CountAsync()).Should().Be(4);
        (await host.DbContext.Labs.CountAsync()).Should().Be(2);
        (await host.DbContext.Machines.CountAsync()).Should().Be(10);
        (await host.DbContext.Tickets.CountAsync()).Should().Be(7);
        (await host.UserManager.CheckPasswordAsync(existingAdmin, existingPassword)).Should().BeTrue();
        (await host.UserManager.IsInRoleAsync(existingAdmin, Roles.Admin)).Should().BeTrue();

        foreach (var (emailKey, passwordKey, role) in DemoCredentials)
        {
            var email = configuration[emailKey]!;
            var password = configuration[passwordKey]!;
            var user = await host.UserManager.FindByEmailAsync(email);
            user.Should().NotBeNull();
            (await host.UserManager.CheckPasswordAsync(user!, password)).Should().BeTrue();
            (await host.UserManager.IsInRoleAsync(user!, role)).Should().BeTrue();
        }

        var statuses = await host.DbContext.Tickets.Select(ticket => ticket.Status).ToListAsync();
        statuses.Should().BeEquivalentTo(Enum.GetValues<LabDesk.Domain.Enums.TicketStatus>());
        var overdueTicket = await host.DbContext.Tickets.SingleAsync(ticket =>
            ticket.Description.Contains("[LABDESK-SEED:TICKET-001]"));
        overdueTicket.CreatedAtUtc.Should().BeBefore(DateTime.UtcNow.AddDays(-4));
        overdueTicket.DueAtUtc.Should().BeBefore(DateTime.UtcNow);
        overdueTicket.IsOverdue.Should().BeTrue();
        overdueTicket.OverdueAtUtc.Should().NotBeNull();
        (await host.DbContext.Tickets.Where(ticket => ticket.ReporterId ==
            host.DbContext.Users.Where(user => user.Email == configuration["Seed:StudentEmail"])
                .Select(user => user.Id).Single()).AnyAsync(ticket => ticket.Priority == LabDesk.Domain.Enums.Priority.High))
            .Should().BeFalse();
    }

    [Fact]
    public async Task SeedAsync_MissingRequiredAccountConfig_SkipsAllDemoData()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync();

        await DbSeeder.SeedAsync(
            host.Services,
            BuildConfiguration("admin@labdesk.local", includeStudent: false),
            isDevelopment: true);

        (await host.DbContext.Users.CountAsync()).Should().Be(0);
        (await host.DbContext.Labs.CountAsync()).Should().Be(0);
        (await host.DbContext.Machines.CountAsync()).Should().Be(0);
        (await host.DbContext.Tickets.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task SeedAsync_DemoDataDisabledOutsideDevelopment_SkipsAllDemoData()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync();

        await DbSeeder.SeedAsync(host.Services, BuildConfiguration("admin@labdesk.local"), isDevelopment: false);

        (await host.DbContext.Users.CountAsync()).Should().Be(0);
        (await host.DbContext.Labs.CountAsync()).Should().Be(0);
        (await host.DbContext.Machines.CountAsync()).Should().Be(0);
        (await host.DbContext.Tickets.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task SeedAsync_ExistingAdmin_DoesNotChangePasswordAndKeepsAdminRole()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync();
        const string adminEmail = "admin-existing@labdesk.local";
        var oldPassword = AuthSqliteTestHost.NewPassword();
        var newPassword = AuthSqliteTestHost.NewPassword();
        var existingAdmin = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = adminEmail,
            Email = adminEmail,
            FullName = "Existing Admin",
            IsActive = true
        };
        (await host.UserManager.CreateAsync(existingAdmin, oldPassword)).Succeeded.Should().BeTrue();
        (await host.UserManager.AddToRoleAsync(existingAdmin, Roles.Admin)).Succeeded.Should().BeTrue();
        var configuration = BuildConfiguration(adminEmail);
        configuration["Seed:AdminPassword"] = newPassword;

        await DbSeeder.SeedAsync(host.Services, configuration, isDevelopment: true);

        (await host.UserManager.CheckPasswordAsync(existingAdmin, oldPassword)).Should().BeTrue();
        (await host.UserManager.CheckPasswordAsync(existingAdmin, newPassword)).Should().BeFalse();
        (await host.UserManager.IsInRoleAsync(existingAdmin, Roles.Admin)).Should().BeTrue();
    }

    [Fact]
    public async Task SeedAsync_ExistingAccountMissingRole_LogsWarningAndSkipsAllDemoData()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync();
        using var logProvider = new CapturingLoggerProvider();
        host.Services.GetRequiredService<ILoggerFactory>().AddProvider(logProvider);
        var email = "technician@labdesk.local";
        var existingUser = new AppUser
        {
            Id = Guid.NewGuid(), UserName = email, Email = email,
            FullName = "Existing user", IsActive = true
        };
        (await host.UserManager.CreateAsync(existingUser, AuthSqliteTestHost.NewPassword())).Succeeded.Should().BeTrue();

        await DbSeeder.SeedAsync(host.Services, BuildConfiguration("admin@labdesk.local"), isDevelopment: true);

        (await host.DbContext.Users.CountAsync()).Should().Be(1);
        (await host.DbContext.Labs.CountAsync()).Should().Be(0);
        (await host.DbContext.Machines.CountAsync()).Should().Be(0);
        (await host.DbContext.Tickets.CountAsync()).Should().Be(0);
        (await host.UserManager.IsInRoleAsync(existingUser, Roles.Technician)).Should().BeFalse();
        logProvider.Entries.Should().Contain(entry => entry.Level == LogLevel.Warning &&
            entry.Message.Contains(email, StringComparison.Ordinal) &&
            entry.Message.Contains(Roles.Technician, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SeedAsync_DuplicateConfiguredEmails_SkipsAllDemoData()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync();
        var configuration = BuildConfiguration("Admin@labdesk.local");
        var values = configuration.AsEnumerable().ToDictionary(pair => pair.Key, pair => pair.Value);
        values["Seed:TechnicianEmail"] = "admin@LABDESK.local";
        var duplicateConfiguration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        await DbSeeder.SeedAsync(host.Services, duplicateConfiguration, isDevelopment: true);

        (await host.DbContext.Users.CountAsync()).Should().Be(0);
        (await host.DbContext.Labs.CountAsync()).Should().Be(0);
        (await host.DbContext.Machines.CountAsync()).Should().Be(0);
        (await host.DbContext.Tickets.CountAsync()).Should().Be(0);
    }

    private static readonly (string EmailKey, string PasswordKey, string Role)[] DemoCredentials =
    [
        ("Seed:AdminEmail", "Seed:AdminPassword", Roles.Admin),
        ("Seed:TechnicianEmail", "Seed:TechnicianPassword", Roles.Technician),
        ("Seed:LecturerEmail", "Seed:LecturerPassword", Roles.Lecturer),
        ("Seed:StudentEmail", "Seed:StudentPassword", Roles.Student)
    ];

    private static IConfiguration BuildConfiguration(string adminEmail, bool includeStudent = true)
    {
        var values = new Dictionary<string, string?>
        {
            ["Seed:AdminEmail"] = adminEmail,
            ["Seed:AdminPassword"] = AuthSqliteTestHost.NewPassword(),
            ["Seed:TechnicianEmail"] = "technician@labdesk.local",
            ["Seed:TechnicianPassword"] = AuthSqliteTestHost.NewPassword(),
            ["Seed:LecturerEmail"] = "lecturer@labdesk.local",
            ["Seed:LecturerPassword"] = AuthSqliteTestHost.NewPassword()
        };
        if (includeStudent)
        {
            values["Seed:StudentEmail"] = "student@labdesk.local";
            values["Seed:StudentPassword"] = AuthSqliteTestHost.NewPassword();
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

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
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => entries.Add((logLevel, formatter(state, exception)));
    }
}
