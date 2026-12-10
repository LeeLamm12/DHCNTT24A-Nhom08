using Microsoft.Extensions.DependencyInjection;
using LabDesk.Application.Tickets;

namespace LabDesk.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<ITicketEventPublisher, LoggingTicketEventPublisher>();
        return services;
    }
}
