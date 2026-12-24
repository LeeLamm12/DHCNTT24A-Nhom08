using LabDesk.Application.Common;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Tickets;

public sealed record GetTicketByIdQuery(Guid TicketId);

public sealed class GetTicketByIdQueryHandler(ITicketRepository tickets, ICurrentUser currentUser)
{
    public async Task<TicketDto> HandleAsync(GetTicketByIdQuery query, CancellationToken cancellationToken = default)
    {
        var ticket = await tickets.GetByIdAsync(query.TicketId, cancellationToken).ConfigureAwait(false);
        if (ticket is null || !TicketPermissions.CanView(currentUser, ticket))
        {
            throw new NotFoundException("Không tìm thấy phiếu.");
        }

        return ticket.ToDto();
    }
}
