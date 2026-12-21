using LabDesk.Domain.Entities;
using Microsoft.AspNetCore.Authorization;

namespace LabDesk.API.Security;

public static class Policies
{
    public const string AdminOnly = "AdminOnly";
    public const string StaffOnly = "StaffOnly";
    public const string Reporter = "Reporter";

    public static void Configure(AuthorizationOptions options)
    {
        options.AddPolicy(AdminOnly, policy => policy.RequireRole(Roles.Admin));
        options.AddPolicy(StaffOnly, policy => policy.RequireRole(Roles.Admin, Roles.Technician));
        options.AddPolicy(Reporter, policy => policy.RequireRole(Roles.Student, Roles.Lecturer));
    }
}
