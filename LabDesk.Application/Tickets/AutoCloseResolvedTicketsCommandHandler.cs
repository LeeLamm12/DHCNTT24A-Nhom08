using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Tickets;

public sealed record AutoCloseResolvedTicketsCommand(TimeSpan CloseAfter);

public sealed class AutoCloseResolvedTicketsCommandHandler(
    ITicketRepository tickets,
    IUnitOfWork unitOfWork,
    ITicketEventPublisher events,
    TimeProvider clock)
{
    public async Task<int> HandleAsync(
        AutoCloseResolvedTicketsCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var candidates = await tickets
            .GetResolvedBeforeAsync(nowUtc - command.CloseAfter, cancellationToken)
            .ConfigureAwait(false);

        if (candidates.Count == 0)
        {
            return 0;
        }

        foreach (var ticket in candidates)
        {
            // Guid.Empty: the system closed the ticket, not a user.
            ticket.Close(Guid.Empty, nowUtc);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        foreach (var ticket in candidates)
        {
            await events.PublishAsync(
                    TicketEvent.StatusChanged(ticket, TicketStatus.Resolved, Guid.Empty),
                    cancellationToken)
                .ConfigureAwait(false);
        }

        return candidates.Count;
    }
}
