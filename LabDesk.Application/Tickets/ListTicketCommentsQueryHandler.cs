using LabDesk.Application.Common;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Tickets;

public sealed record ListTicketCommentsQuery(Guid TicketId, PageRequest PageRequest);

public sealed class ListTicketCommentsQueryHandler(
    ITicketRepository tickets,
    ITicketCommentRepository comments,
    ICurrentUser currentUser)
{
    public async Task<PagedResult<TicketCommentDto>> HandleAsync(
        ListTicketCommentsQuery query,
        CancellationToken cancellationToken = default)
    {
        var ticket = await tickets.GetByIdAsync(query.TicketId, cancellationToken).ConfigureAwait(false);
        if (ticket is null || !TicketPermissions.CanView(currentUser, ticket))
        {
            throw new NotFoundException("Không tìm thấy phiếu.");
        }

        var (items, totalCount) = await comments
            .ListByTicketAsync(ticket.Id, query.PageRequest.Page, query.PageRequest.PageSize, cancellationToken)
            .ConfigureAwait(false);

        return new PagedResult<TicketCommentDto>(
            items.Select(comment => comment.ToDto()).ToArray(),
            query.PageRequest.Page,
            query.PageRequest.PageSize,
            totalCount);
    }
}
