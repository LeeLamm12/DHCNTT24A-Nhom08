using LabDesk.Application.Common;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;
using LabDesk.Domain.Queries;

namespace LabDesk.Application.Tickets;

public sealed record ListTicketsQuery(
    TicketStatus? Status,
    Priority? Priority,
    bool? IsOverdue,
    string? Search,
    PageRequest PageRequest);

public sealed class ListTicketsQueryHandler(ITicketRepository tickets, ICurrentUser currentUser)
{
    public async Task<PagedResult<TicketSummaryDto>> HandleAsync(
        ListTicketsQuery query,
        CancellationToken cancellationToken = default)
    {
        var (reporterId, assigneeId, includeNewUnassigned) = currentUser.Role switch
        {
            Roles.Admin => ((Guid?)null, (Guid?)null, false),
            Roles.Technician => ((Guid?)null, currentUser.UserId, true),
            Roles.Student or Roles.Lecturer => (currentUser.UserId, (Guid?)null, false),
            _ => throw new ForbiddenException("Bạn không có quyền xem danh sách phiếu.")
        };

        var filter = new TicketQueryFilter(
            reporterId,
            assigneeId,
            includeNewUnassigned,
            query.Status,
            query.Priority,
            query.IsOverdue,
            query.Search?.Trim(),
            query.PageRequest.Page,
            query.PageRequest.PageSize);

        var (items, totalCount) = await tickets.ListAsync(filter, cancellationToken).ConfigureAwait(false);
        return new PagedResult<TicketSummaryDto>(items.Select(ticket => ticket.ToSummaryDto()).ToArray(),
            query.PageRequest.Page, query.PageRequest.PageSize, totalCount);
    }
}
