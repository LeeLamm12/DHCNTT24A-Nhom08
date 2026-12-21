using LabDesk.Application.Abstractions;
using LabDesk.Infrastructure.Auth;
using LabDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace LabDesk.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IQrTokenService, QrTokenService>();

        services.AddIdentityCore<AppUser>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<IdentityRole<Guid>>();

        services.AddScoped<IPasswordHasher<AppUser>, Argon2PasswordHasher>();
        services.AddScoped<IUserDirectory, IdentityUserDirectory>();
        services.AddOptions<JwtSettings>()
            .Bind(configuration.GetSection(JwtSettings.SectionName))
            .Validate(settings => settings.IsValid, "JwtSettings requires Issuer, Audience, a Secret of at least 32 bytes, and a positive AccessMinutes value.")
            .ValidateOnStart();
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        return services;
    }
}