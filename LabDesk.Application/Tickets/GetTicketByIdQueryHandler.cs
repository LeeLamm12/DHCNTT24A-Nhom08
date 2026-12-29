using LabDesk.Application.Common;
using LabDesk.Domain.Interfaces;
using LabDesk.Domain.Queries;

namespace LabDesk.Application.Tickets;

public sealed record GetTicketByIdQuery(Guid TicketId);

public sealed class GetTicketByIdQueryHandler(ITicketRepository tickets, ICurrentUser currentUser)
{
    public async Task<TicketDto> HandleAsync(GetTicketByIdQuery query, CancellationToken cancellationToken = default)
    {
        if (!TicketAccessScope.TryCreateForUser(currentUser.Role, currentUser.UserId, out var accessScope))
        {
            throw new NotFoundException("Không tìm thấy phiếu.");
        }

        var ticket = await tickets.GetByIdAsync(query.TicketId, accessScope!, cancellationToken).ConfigureAwait(false);
        if (ticket is null)
        {
            throw new NotFoundException("Không tìm thấy phiếu.");
        }

        return ticket.ToDto();
    }
}
