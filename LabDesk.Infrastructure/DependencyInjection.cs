using System.Data.Common;
using LabDesk.Application.Abstractions;
using LabDesk.Application.Tickets;
using LabDesk.Application.Reports;
using LabDesk.Domain.Interfaces;
using LabDesk.Infrastructure.Auth;
using LabDesk.Infrastructure.Persistence;
using LabDesk.Infrastructure.Persistence.Repositories;
using LabDesk.Infrastructure.Sla;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using LabDesk.Infrastructure.Background;
using Npgsql;
using LabDesk.Infrastructure.Reports;

namespace LabDesk.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            var connectionString = serviceProvider.GetRequiredService<IConfiguration>().GetConnectionString("Default");
            options.UseNpgsql(connectionString);
        });

        services.AddScoped<IUnitOfWork>(serviceProvider => serviceProvider.GetRequiredService<AppDbContext>());
        services.AddScoped<ILabRepository, LabRepository>();
        services.AddScoped<IMachineRepository, MachineRepository>();
        services.AddScoped<TicketRepository>();
        services.AddScoped<ITicketRepository>(serviceProvider => new LoggingTicketRepository(
            serviceProvider.GetRequiredService<TicketRepository>(),
            serviceProvider.GetRequiredService<ILogger<LoggingTicketRepository>>()));
        services.AddScoped<ITicketCommentRepository, TicketCommentRepository>();
        services.AddScoped<ITicketReportQuery>(serviceProvider =>
            new DapperTicketReportQuery(_ =>
            {
                var connectionString = serviceProvider.GetRequiredService<IConfiguration>()
                    .GetConnectionString("Default");
                if (string.IsNullOrWhiteSpace(connectionString))
                {
                    throw new InvalidOperationException("ConnectionStrings:Default is required for ticket reports.");
                }

                return ValueTask.FromResult<DbConnection>(new NpgsqlConnection(connectionString));
            }));
        services.AddSingleton<IReportExporter, JsonReportExporter>();
        services.AddSingleton<IReportExporter, CsvReportExporter>();
        services.AddSingleton<ReportExporterResolver>();

        services.AddSingleton<IQrTokenService, QrTokenService>();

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
        services.AddScoped<IUserDirectory, IdentityUserDirectory>();
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<IRefreshTokenStore, RefreshTokenStore>();
        services.AddOptions<JwtSettings>()
            .Bind(configuration.GetSection(JwtSettings.SectionName))
            .Validate(settings => settings.IsValid, "JwtSettings requires Issuer, Audience, a Secret of at least 32 bytes, and a positive AccessMinutes value.")
            .ValidateOnStart();
        services.AddOptions<SlaOptions>()
            .Bind(configuration.GetSection(SlaOptions.SectionName))
            .Validate(settings => settings.IsValid, "Sla requires positive CriticalHours, HighHours, NormalHours, and LowHours values.")
            .ValidateOnStart();
        services.AddScoped<ISlaPolicy, ConfiguredSlaPolicy>();
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.AddHostedService<OverdueTicketMarker>();
        services.AddOptions<AutoCloseOptions>()
            .Bind(configuration.GetSection(AutoCloseOptions.SectionName))
            .Validate(settings => settings.IsValid, "AutoClose requires a positive Days value.")
            .ValidateOnStart();
        services.AddHostedService<ResolvedTicketCloser>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        return services;
    }
}
