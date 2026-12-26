using LabDesk.Domain.Entities;
using LabDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LabDesk.Infrastructure.Auth;

public static class IdentitySeeder
{
    public const string EnableAdminConfigKey = "Seed:EnableAdmin";
    public const string AdminEmailConfigKey = "Seed:AdminEmail";
    public const string AdminPasswordConfigKey = "Seed:AdminPassword";

    public static readonly string[] AllRoles =
    [
        Roles.Student,
        Roles.Lecturer,
        Roles.Technician,
        Roles.Admin
    ];

    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration,
        bool isDevelopment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var roleManager = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = services.GetRequiredService<UserManager<AppUser>>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(IdentitySeeder));

        await SeedRolesAsync(roleManager, cancellationToken).ConfigureAwait(false);

        var enableAdmin = isDevelopment ||
                          (bool.TryParse(configuration[EnableAdminConfigKey], out var configuredEnableAdmin) &&
                           configuredEnableAdmin);
        if (!enableAdmin)
        {
            return;
        }

        await SeedAdminAsync(userManager, configuration, logger, cancellationToken).ConfigureAwait(false);
    }

    private static async Task SeedRolesAsync(
        RoleManager<IdentityRole<Guid>> roleManager,
        CancellationToken cancellationToken)
    {
        foreach (var roleName in AllRoles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await roleManager.RoleExistsAsync(roleName).ConfigureAwait(false))
            {
                continue;
            }

            var createRoleResult = await roleManager.CreateAsync(new IdentityRole<Guid>(roleName))
                .ConfigureAwait(false);
            EnsureSucceeded(createRoleResult, $"Failed to create role '{roleName}'.");
        }
    }

    private static async Task SeedAdminAsync(
        UserManager<AppUser> userManager,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var adminEmail = configuration[AdminEmailConfigKey]?.Trim();
        var adminPassword = configuration[AdminPasswordConfigKey];

        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogWarning(
                "Skipping Admin seed because configuration keys '{EmailKey}' and/or '{PasswordKey}' are missing.",
                AdminEmailConfigKey,
                AdminPasswordConfigKey);
            return;
        }

        var existingUser = await userManager.FindByEmailAsync(adminEmail).ConfigureAwait(false);
        if (existingUser is null)
        {
            var adminUser = new AppUser
            {
                Id = Guid.NewGuid(),
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "System Administrator",
                IsActive = true,
                EmailConfirmed = true
            };

            var createUserResult = await userManager.CreateAsync(adminUser, adminPassword).ConfigureAwait(false);
            EnsureSucceeded(createUserResult, $"Failed to create seeded Admin user '{adminEmail}'.");

            var addRoleResult = await userManager.AddToRoleAsync(adminUser, Roles.Admin).ConfigureAwait(false);
            if (!addRoleResult.Succeeded)
            {
                var deleteResult = await userManager.DeleteAsync(adminUser).ConfigureAwait(false);
                var details = FormatErrors(addRoleResult);
                if (!deleteResult.Succeeded)
                {
                    details = $"{details}; cleanup delete failed: {FormatErrors(deleteResult)}";
                }

                throw new InvalidOperationException(
                    $"Failed to assign '{Roles.Admin}' role to seeded user '{adminEmail}': {details}");
            }

            logger.LogInformation("Seeded Admin account '{Email}'.", adminEmail);
            return;
        }

        if (!await userManager.IsInRoleAsync(existingUser, Roles.Admin).ConfigureAwait(false))
        {
            logger.LogWarning(
                "Skipping Admin seed because '{Email}' already exists without the '{Role}' role.",
                adminEmail,
                Roles.Admin);
        }
    }

    private static void EnsureSucceeded(IdentityResult result, string context)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"{context} {FormatErrors(result)}");
        }
    }

    private static string FormatErrors(IdentityResult result) =>
        string.Join("; ", result.Errors.Select(error => $"{error.Code}: {error.Description}"));
}
