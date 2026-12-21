using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;

namespace LabDesk.Application.Tickets;

public enum TicketEventType
{
    Created,
    StatusChanged,
    Overdue
}

public sealed record TicketEvent(
    TicketEventType Type,
    Guid TicketId,
    string Code,
    Guid ReporterId,
    Guid? AssigneeId,
    TicketStatus? OldStatus,
    TicketStatus NewStatus,
    Guid? ActorId,
    DateTime OccurredAtUtc)
{
    public static TicketEvent Created(Ticket ticket) => new(
        TicketEventType.Created,
        ticket.Id,
        ticket.Code,
        ticket.ReporterId,
        ticket.AssigneeId,
        null,
        ticket.Status,
        ticket.ReporterId,
        ticket.CreatedAtUtc);

    public static TicketEvent StatusChanged(Ticket ticket, TicketStatus oldStatus, Guid actorId) => new(
        TicketEventType.StatusChanged,
        ticket.Id,
        ticket.Code,
        ticket.ReporterId,
        ticket.AssigneeId,
        oldStatus,
        ticket.Status,
        actorId,
        ticket.History[^1].OccurredAtUtc);

    public static TicketEvent Overdue(Ticket ticket) => new(
        TicketEventType.Overdue,
        ticket.Id,
        ticket.Code,
        ticket.ReporterId,
        ticket.AssigneeId,
        null,
        ticket.Status,
        null,
        ticket.OverdueAtUtc ?? ticket.DueAtUtc);
}
