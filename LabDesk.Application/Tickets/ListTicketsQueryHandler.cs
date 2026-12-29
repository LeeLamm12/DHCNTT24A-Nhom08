using LabDesk.Application.Common;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;
using LabDesk.Domain.Queries;

namespace LabDesk.Application.Tickets;

public sealed record ListTicketsQuery(
    TicketStatus? Status,
    Priority? Priority,
    bool? IsOverdue,
    string? Search,
    PageRequest PageRequest,
    TicketSortBy SortBy = TicketSortBy.CreatedAt,
    bool Descending = true,
    Guid? LabId = null,
    Guid? MachineId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null);

public sealed class ListTicketsQueryHandler(ITicketRepository tickets, ICurrentUser currentUser)
{
    public async Task<PagedResult<TicketSummaryDto>> HandleAsync(
        ListTicketsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!TicketAccessScope.TryCreateForUser(currentUser.Role, currentUser.UserId, out var accessScope))
        {
            throw new ForbiddenException("Bạn không có quyền xem danh sách phiếu.");
        }

        if (!Enum.IsDefined(query.SortBy))
        {
            throw new ArgumentOutOfRangeException(nameof(query), query.SortBy, "Invalid ticket sort option.");
        }

        var fromUtc = query.From?.UtcDateTime;
        var toUtc = query.To?.UtcDateTime;
        if (fromUtc is not null && toUtc is not null && fromUtc >= toUtc)
        {
            throw new ArgumentException("'from' phải nhỏ hơn 'to'.", nameof(query));
        }

        var filter = new TicketQueryFilter(
            accessScope!,
            query.Status,
            query.Priority,
            query.IsOverdue,
            query.Search?.Trim(),
            query.PageRequest.Page,
            query.PageRequest.PageSize,
            query.SortBy,
            query.Descending,
            query.LabId,
            query.MachineId,
            fromUtc,
            toUtc);

        var (items, totalCount) = await tickets.ListAsync(filter, cancellationToken).ConfigureAwait(false);
        return new PagedResult<TicketSummaryDto>(items.Select(ticket => ticket.ToSummaryDto()).ToArray(),
            query.PageRequest.Page, query.PageRequest.PageSize, totalCount);
    }
}
