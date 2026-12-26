using LabDesk.Domain.Enums;

namespace LabDesk.Domain.Queries;

public sealed record TicketQueryFilter(
    Guid? ReporterId,
    Guid? AssigneeId,
    bool IncludeNewUnassigned,
    TicketStatus? Status,
    Priority? Priority,
    bool? IsOverdue,
    string? Search,
    int Page,
    int PageSize,
    TicketSortBy SortBy = TicketSortBy.CreatedAt,
    bool Descending = true);
