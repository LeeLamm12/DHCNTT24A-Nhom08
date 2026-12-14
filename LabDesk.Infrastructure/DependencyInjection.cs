using LabDesk.Application.Abstractions;
using LabDesk.Infrastructure.Auth;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LabDesk.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration) => services
            .AddSingleton<IQrTokenService, QrTokenService>();
}