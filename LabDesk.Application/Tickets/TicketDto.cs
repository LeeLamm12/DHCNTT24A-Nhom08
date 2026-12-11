using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;

namespace LabDesk.Application.Tickets;

public sealed record TicketHistoryDto(
    TicketStatus? FromStatus,
    TicketStatus ToStatus,
    Guid ActorId,
    string? Note,
    DateTime OccurredAtUtc);

public sealed record TicketDto(
    Guid Id,
    string Code,
    Guid MachineId,
    Guid ReporterId,
    Guid? AssigneeId,
    IssueCategory Category,
    Priority Priority,
    string Title,
    string Description,
    TicketStatus Status,
    DateTime CreatedAtUtc,
    DateTime DueAtUtc,
    DateTime? ResolvedAtUtc,
    bool IsOverdue,
    DateTime? OverdueAtUtc,
    int ReopenCount,
    IReadOnlyList<TicketHistoryDto> History);

public sealed record TicketSummaryDto(
    Guid Id,
    string Code,
    Guid MachineId,
    Guid ReporterId,
    Guid? AssigneeId,
    IssueCategory Category,
    Priority Priority,
    string Title,
    TicketStatus Status,
    DateTime CreatedAtUtc,
    DateTime DueAtUtc,
    bool IsOverdue);

public static class TicketMappings
{
    public static TicketDto ToDto(this Ticket ticket) => new(
        ticket.Id,
        ticket.Code,
        ticket.MachineId,
        ticket.ReporterId,
        ticket.AssigneeId,
        ticket.Category,
        ticket.Priority,
        ticket.Title,
        ticket.Description,
        ticket.Status,
        ticket.CreatedAtUtc,
        ticket.DueAtUtc,
        ticket.ResolvedAtUtc,
        ticket.IsOverdue,
        ticket.OverdueAtUtc,
        ticket.ReopenCount,
        ticket.History.Select(history => new TicketHistoryDto(
            history.FromStatus,
            history.ToStatus,
            history.ActorId,
            history.Note,
            history.OccurredAtUtc)).ToArray());

    public static TicketSummaryDto ToSummaryDto(this Ticket ticket) => new(
        ticket.Id,
        ticket.Code,
        ticket.MachineId,
        ticket.ReporterId,
        ticket.AssigneeId,
        ticket.Category,
        ticket.Priority,
        ticket.Title,
        ticket.Status,
        ticket.CreatedAtUtc,
        ticket.DueAtUtc,
        ticket.IsOverdue);
}
