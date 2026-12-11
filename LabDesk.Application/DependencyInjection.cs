using Microsoft.Extensions.DependencyInjection;
using LabDesk.Application.Tickets;
using LabDesk.Application.Auth;
using LabDesk.Application.Labs;

namespace LabDesk.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<ITicketEventPublisher, LoggingTicketEventPublisher>();
        services.AddScoped<RegisterCommandHandler>();
        services.AddScoped<LoginCommandHandler>();
        services.AddScoped<RefreshCommandHandler>();
        services.AddScoped<LogoutCommandHandler>();
        services.AddScoped<CreateLabCommandHandler>();
        services.AddScoped<UpdateLabCommandHandler>();
        services.AddScoped<DeleteLabCommandHandler>();
        services.AddScoped<GetLabByIdQueryHandler>();
        services.AddScoped<ListLabsQueryHandler>();
        services.AddScoped<CreateTicketCommandHandler>();
        services.AddScoped<ChangeTicketStatusCommandHandler>();
        services.AddScoped<ChangeTicketPriorityCommandHandler>();
        services.AddScoped<GetTicketByIdQueryHandler>();
        services.AddScoped<ListTicketsQueryHandler>();
        return services;
    }
}
