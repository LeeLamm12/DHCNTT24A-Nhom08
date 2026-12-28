using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LabDesk.Infrastructure.Persistence;

public static class DbSeeder
{
    private const string EnableDemoDataConfigKey = "Seed:EnableDemoData";

    private static readonly (string Role, string EmailKey, string PasswordKey, string FullName)[] DemoAccounts =
    [
        (Roles.Admin, "Seed:AdminEmail", "Seed:AdminPassword", "System Administrator"),
        (Roles.Technician, "Seed:TechnicianEmail", "Seed:TechnicianPassword", "Demo Technician"),
        (Roles.Lecturer, "Seed:LecturerEmail", "Seed:LecturerPassword", "Demo Lecturer"),
        (Roles.Student, "Seed:StudentEmail", "Seed:StudentPassword", "Demo Student")
    ];

    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration,
        bool isDevelopment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DbSeeder));
        var enableDemoData = isDevelopment || configuration.GetValue<bool>(EnableDemoDataConfigKey);
        if (!enableDemoData)
        {
            logger.LogInformation("Skipping demo data seed because demo seeding is disabled.");
            return;
        }

        var accounts = new List<(string Role, string Email, string Password, string FullName)>();
        var missingKeys = new List<string>();
        foreach (var (role, emailKey, passwordKey, fullName) in DemoAccounts)
        {
            var email = configuration[emailKey]?.Trim();
            var password = configuration[passwordKey];
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                if (string.IsNullOrWhiteSpace(email)) missingKeys.Add(emailKey);
                if (string.IsNullOrWhiteSpace(password)) missingKeys.Add(passwordKey);
                continue;
            }

            accounts.Add((role, email, password, fullName));
        }

        if (missingKeys.Count > 0)
        {
            logger.LogWarning(
                "Skipping all demo data seed because required account configuration is missing: {ConfigKeys}.",
                string.Join(", ", missingKeys));
            return;
        }

        var duplicateEmails = accounts
            .GroupBy(account => account.Email, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToArray();
        if (duplicateEmails.Length > 0)
        {
            logger.LogWarning(
                "Skipping all demo data seed because configured account emails must be unique: {Emails}.",
                string.Join(", ", duplicateEmails));
            return;
        }

        var userManager = services.GetRequiredService<UserManager<AppUser>>();
        var existingAccounts = new Dictionary<string, AppUser>(StringComparer.Ordinal);
        var accountsMissingRoles = new List<(string Email, string Role)>();
        foreach (var account in accounts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existingUser = await userManager.FindByEmailAsync(account.Email).ConfigureAwait(false);
            if (existingUser is null) continue;
            existingAccounts.Add(account.Email, existingUser);
            if (!await userManager.IsInRoleAsync(existingUser, account.Role).ConfigureAwait(false))
            {
                accountsMissingRoles.Add((account.Email, account.Role));
            }
        }

        if (accountsMissingRoles.Count > 0)
        {
            foreach (var (email, role) in accountsMissingRoles)
            {
                logger.LogWarning(
                    "Skipping all demo data seed because '{Email}' already exists without the '{Role}' role.",
                    email,
                    role);
            }

            return;
        }

        var usersByRole = new Dictionary<string, AppUser>(StringComparer.Ordinal);
        foreach (var account in accounts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            existingAccounts.TryGetValue(account.Email, out var user);
            if (user is null)
            {
                user = new AppUser
                {
                    Id = Guid.NewGuid(),
                    UserName = account.Email,
                    Email = account.Email,
                    FullName = account.FullName,
                    IsActive = true,
                    EmailConfirmed = true
                };
                var createResult = await userManager.CreateAsync(user, account.Password).ConfigureAwait(false);
                EnsureSucceeded(createResult, $"Failed to create demo account '{account.Email}'.");
                logger.LogInformation("Created demo account for role '{Role}'.", account.Role);
            }

            if (!existingAccounts.ContainsKey(account.Email))
            {
                var roleResult = await userManager.AddToRoleAsync(user, account.Role).ConfigureAwait(false);
                EnsureSucceeded(roleResult, $"Failed to assign role '{account.Role}' to '{account.Email}'.");
            }

            usersByRole[account.Role] = user;
        }

        var dbContext = services.GetRequiredService<AppDbContext>();
        await SeedBusinessDataAsync(dbContext, usersByRole, logger, cancellationToken).ConfigureAwait(false);
    }

    private static async Task SeedBusinessDataAsync(
        AppDbContext dbContext,
        IReadOnlyDictionary<string, AppUser> users,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var labDefinitions = new[]
        {
            (Name: "LabDesk Computer Lab A", Location: "Building A, Room 101"),
            (Name: "LabDesk Computer Lab B", Location: "Building B, Room 202")
        };
        var labsByName = await dbContext.Labs.ToDictionaryAsync(lab => lab.Name, cancellationToken)
            .ConfigureAwait(false);
        foreach (var definition in labDefinitions)
        {
            if (labsByName.ContainsKey(definition.Name)) continue;
            var lab = Lab.Create(definition.Name, definition.Location);
            dbContext.Labs.Add(lab);
            labsByName.Add(lab.Name, lab);
        }

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var machineDefinitions = Enumerable.Range(1, 10)
            .Select(index =>
            {
                var labName = index <= 5 ? labDefinitions[0].Name : labDefinitions[1].Name;
                return (Code: $"DEMO-PC-{index:000}", LabName: labName);
            })
            .ToArray();
        var existingMachineCodes = await dbContext.Machines
            .Select(machine => machine.Code)
            .ToHashSetAsync(cancellationToken)
            .ConfigureAwait(false);
        var machinesByCode = await dbContext.Machines.ToDictionaryAsync(machine => machine.Code, cancellationToken)
            .ConfigureAwait(false);
        foreach (var definition in machineDefinitions)
        {
            if (existingMachineCodes.Contains(definition.Code)) continue;
            var machine = Machine.Create(definition.Code, labsByName[definition.LabName].Id);
            dbContext.Machines.Add(machine);
            machinesByCode.Add(machine.Code, machine);
        }

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var nowUtc = DateTime.UtcNow;
        var studentId = users[Roles.Student].Id;
        var lecturerId = users[Roles.Lecturer].Id;
        var technicianId = users[Roles.Technician].Id;
        var ticketDefinitions = new (string Marker, string MachineCode, string Title, TicketStatus Status, bool Overdue)[]
        {
            ("[LABDESK-SEED:TICKET-001]", "DEMO-PC-001", "Computer does not start", TicketStatus.New, true),
            ("[LABDESK-SEED:TICKET-002]", "DEMO-PC-002", "Keyboard replacement", TicketStatus.Assigned, false),
            ("[LABDESK-SEED:TICKET-003]", "DEMO-PC-003", "Network connection is unstable", TicketStatus.InProgress, false),
            ("[LABDESK-SEED:TICKET-004]", "DEMO-PC-006", "Install classroom software", TicketStatus.Resolved, false),
            ("[LABDESK-SEED:TICKET-005]", "DEMO-PC-007", "Projector display issue", TicketStatus.Closed, false),
            ("[LABDESK-SEED:TICKET-006]", "DEMO-PC-008", "Unsupported personal device", TicketStatus.Rejected, false),
            ("[LABDESK-SEED:TICKET-007]", "DEMO-PC-009", "Duplicate maintenance request", TicketStatus.Cancelled, false)
        };
        var existingDescriptions = await dbContext.Tickets
            .Select(ticket => ticket.Description)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (var definition in ticketDefinitions)
        {
            if (existingDescriptions.Any(description => description.Contains(definition.Marker, StringComparison.Ordinal)))
            {
                continue;
            }

            var createdAtUtc = definition.Overdue ? nowUtc.AddDays(-5) : nowUtc;
            var dueAtUtc = definition.Overdue ? nowUtc.AddDays(-1) : nowUtc.AddDays(2);
            var ticket = Ticket.Create(
                machinesByCode[definition.MachineCode].Id,
                studentId,
                IssueCategory.Hardware,
                Priority.Normal,
                definition.Title,
                $"Demo request {definition.Marker}. Please inspect and update the ticket.",
                createdAtUtc,
                dueAtUtc);

            switch (definition.Status)
            {
                case TicketStatus.New:
                    break;
                case TicketStatus.Assigned:
                    ticket.Assign(technicianId, technicianId, nowUtc);
                    break;
                case TicketStatus.InProgress:
                    ticket.Assign(technicianId, technicianId, nowUtc);
                    ticket.Start(technicianId, nowUtc);
                    break;
                case TicketStatus.Resolved:
                    ticket.Assign(technicianId, technicianId, nowUtc);
                    ticket.Start(technicianId, nowUtc);
                    ticket.Resolve("Demo issue resolved.", technicianId, nowUtc);
                    break;
                case TicketStatus.Closed:
                    ticket.Assign(technicianId, technicianId, nowUtc);
                    ticket.Start(technicianId, nowUtc);
                    ticket.Resolve("Demo issue resolved.", technicianId, nowUtc);
                    ticket.Close(lecturerId, nowUtc);
                    break;
                case TicketStatus.Rejected:
                    ticket.Reject("Demo request is outside the supported scope.", technicianId, nowUtc);
                    break;
                case TicketStatus.Cancelled:
                    ticket.Cancel(studentId, nowUtc);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(definition.Status), definition.Status, null);
            }

            if (definition.Overdue && !ticket.MarkOverdue(nowUtc))
            {
                throw new InvalidOperationException($"Could not mark demo ticket '{definition.Marker}' overdue.");
            }

            dbContext.Tickets.Add(ticket);
        }

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        logger.LogInformation("Demo business data seed completed.");
    }

    private static void EnsureSucceeded(IdentityResult result, string context)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(error => $"{error.Code}: {error.Description}"));
            throw new InvalidOperationException($"{context} {errors}");
        }
    }
}
