using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;

namespace LabDesk.Domain.Queries;

public sealed record TicketAccessScope
{
    private TicketAccessScope(Kind kind, Guid userId)
    {
        ScopeKind = kind;
        UserId = userId;
    }

    private Kind ScopeKind { get; }
    public Guid UserId { get; }

    public static TicketAccessScope All { get; } = new(Kind.All, Guid.Empty);

    public static TicketAccessScope ForReporter(Guid reporterId)
    {
        if (reporterId == Guid.Empty) throw new ArgumentException("User ID cannot be empty.", nameof(reporterId));
        return new TicketAccessScope(Kind.Reporter, reporterId);
    }

    public static TicketAccessScope ForTechnician(Guid technicianId)
    {
        if (technicianId == Guid.Empty) throw new ArgumentException("User ID cannot be empty.", nameof(technicianId));
        return new TicketAccessScope(Kind.Technician, technicianId);
    }

    public static bool TryCreateForUser(string role, Guid userId, out TicketAccessScope? scope)
    {
        scope = role switch
        {
            Roles.Admin => All,
            Roles.Student or Roles.Lecturer => ForReporter(userId),
            Roles.Technician => ForTechnician(userId),
            _ => null
        };

        return scope is not null;
    }

    public IQueryable<Ticket> ApplyTo(IQueryable<Ticket> tickets) => ScopeKind switch
    {
        Kind.All => tickets,
        Kind.Reporter => tickets.Where(ticket => ticket.ReporterId == UserId),
        Kind.Technician => tickets.Where(ticket =>
            ticket.AssigneeId == UserId ||
            (ticket.Status == TicketStatus.New && ticket.AssigneeId == null)),
        _ => throw new InvalidOperationException("Invalid ticket access scope.")
    };

    private enum Kind
    {
        All,
        Reporter,
        Technician
    }
}
