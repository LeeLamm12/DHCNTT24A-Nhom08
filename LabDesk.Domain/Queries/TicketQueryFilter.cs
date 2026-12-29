using LabDesk.Domain.Enums;

namespace LabDesk.Domain.Queries;

public sealed record TicketQueryFilter(
    TicketAccessScope AccessScope,
    TicketStatus? Status,
    Priority? Priority,
    bool? IsOverdue,
    string? Search,
    int Page,
    int PageSize,
    TicketSortBy SortBy = TicketSortBy.CreatedAt,
    bool Descending = true,
    Guid? LabId = null,
    Guid? MachineId = null,
    DateTime? CreatedAtFromUtc = null,
    DateTime? CreatedAtToUtc = null);
