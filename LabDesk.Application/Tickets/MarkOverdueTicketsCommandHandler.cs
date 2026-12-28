
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Tickets;

public sealed record MarkOverdueTicketsCommand;

public sealed class MarkOverdueTicketsCommandHandler(
    ITicketRepository tickets,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<int> HandleAsync(
        MarkOverdueTicketsCommand command,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.GetUtcNow().UtcDateTime;

        var candidates = await tickets
            .GetOverdueCandidatesAsync(nowUtc, cancellationToken)
            .ConfigureAwait(false);

        var markedCount = 0;

        foreach (var ticket in candidates)
        {
            if (ticket.MarkOverdue(nowUtc))
            {
                markedCount++;
            }
        }

        if (markedCount > 0)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        return markedCount;
    }
}
