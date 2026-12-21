using LabDesk.Application.Abstractions;
using LabDesk.Infrastructure.Qr;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LabDesk.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IQrImageRenderer, QrImageRenderer>();
        return services;
    }
}
