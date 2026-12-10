using LabDesk.Application.Tickets;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;

namespace LabDesk.Tests.Application;

public sealed class TicketEventTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Created_WithTicket_CopiesCreationDetails()
    {
        var ticket = CreateTicket();

        var ticketEvent = TicketEvent.Created(ticket);

        Assert.Equal(TicketEventType.Created, ticketEvent.Type);
        Assert.Equal(ticket.Id, ticketEvent.TicketId);
        Assert.Equal(ticket.ReporterId, ticketEvent.ActorId);
        Assert.Null(ticketEvent.OldStatus);
        Assert.Equal(TicketStatus.New, ticketEvent.NewStatus);
        Assert.Equal(Now, ticketEvent.OccurredAtUtc);
    }

    [Fact]
    public void StatusChanged_WithTicket_CopiesTransitionDetails()
    {
        var ticket = CreateTicket();
        var actorId = Guid.NewGuid();
        ticket.Assign(Guid.NewGuid(), actorId, Now.AddMinutes(1));

        var ticketEvent = TicketEvent.StatusChanged(ticket, TicketStatus.New, actorId);

        Assert.Equal(TicketEventType.StatusChanged, ticketEvent.Type);
        Assert.Equal(TicketStatus.New, ticketEvent.OldStatus);
        Assert.Equal(TicketStatus.Assigned, ticketEvent.NewStatus);
        Assert.Equal(actorId, ticketEvent.ActorId);
        Assert.Equal(Now.AddMinutes(1), ticketEvent.OccurredAtUtc);
    }

    [Fact]
    public void Overdue_WithMarkedTicket_UsesOverdueTimestamp()
    {
        var ticket = Ticket.Create(Guid.NewGuid(), Guid.NewGuid(), IssueCategory.Hardware, Priority.Normal,
            "No power", "Computer does not start.", Now, Now.AddMinutes(1));
        ticket.MarkOverdue(Now.AddMinutes(2));

        var ticketEvent = TicketEvent.Overdue(ticket);

        Assert.Equal(TicketEventType.Overdue, ticketEvent.Type);
        Assert.Equal(TicketStatus.New, ticketEvent.NewStatus);
        Assert.Equal(Now.AddMinutes(2), ticketEvent.OccurredAtUtc);
    }

    private static Ticket CreateTicket() => Ticket.Create(
        Guid.NewGuid(), Guid.NewGuid(), IssueCategory.Hardware, Priority.Normal,
        "No power", "Computer does not start.", Now, Now.AddDays(1));
}
