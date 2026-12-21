using Microsoft.Extensions.Logging;

namespace LabDesk.Application.Tickets;

public sealed class LoggingTicketEventPublisher(ILogger<LoggingTicketEventPublisher> logger) : ITicketEventPublisher
{
    public Task PublishAsync(TicketEvent ticketEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Ticket event {EventType} for {TicketCode}: {OldStatus} -> {NewStatus} at {OccurredAtUtc}",
            ticketEvent.Type,
            ticketEvent.Code,
            ticketEvent.OldStatus,
            ticketEvent.NewStatus,
            ticketEvent.OccurredAtUtc);

        return Task.CompletedTask;
    }
}
