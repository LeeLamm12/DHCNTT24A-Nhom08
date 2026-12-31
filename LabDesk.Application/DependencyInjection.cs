using Microsoft.Extensions.DependencyInjection;
using LabDesk.Application.Tickets;
using LabDesk.Application.Auth;
using LabDesk.Application.Labs;
using LabDesk.Application.Machines.Handlers;
using LabDesk.Application.Users;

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
        services.AddScoped<CreateMachineCommandHandler>();
        services.AddScoped<UpdateMachineCommandHandler>();
        services.AddScoped<RetireMachineCommandHandler>();
        services.AddScoped<DeleteMachineCommandHandler>();
        services.AddScoped<GetMachineByIdQueryHandler>();
        services.AddScoped<GetMachineByCodeQueryHandler>();
        services.AddScoped<ListMachinesByLabQueryHandler>();
        services.AddScoped<CreateTicketCommandHandler>();
        services.AddScoped<ChangeTicketStatusCommandHandler>();
        services.AddScoped<ChangeTicketPriorityCommandHandler>();
        services.AddScoped<GetTicketByIdQueryHandler>();
        services.AddScoped<ListTicketsQueryHandler>();
        services.AddScoped<AddTicketCommentCommandHandler>();
        services.AddScoped<ListTicketCommentsQueryHandler>();
        services.AddScoped<MarkOverdueTicketsCommandHandler>();
        services.AddScoped<AutoCloseResolvedTicketsCommandHandler>();
        services.AddScoped<SetUserActiveCommandHandler>();
        return services;
    }
}
