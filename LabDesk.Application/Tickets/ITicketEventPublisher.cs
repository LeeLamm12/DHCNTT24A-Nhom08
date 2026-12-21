namespace LabDesk.Application.Tickets;

public interface ITicketEventPublisher
{
    Task PublishAsync(TicketEvent ticketEvent, CancellationToken cancellationToken = default);
}
