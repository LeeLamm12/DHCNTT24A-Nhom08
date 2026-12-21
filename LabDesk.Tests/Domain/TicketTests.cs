using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;

namespace LabDesk.Tests.Domain;

public sealed class TicketTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_WithEmptyTitle_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => CreateTicket(title: ""));
    }

    [Fact]
    public void Create_WithValidData_StartsNewWithOneHistory()
    {
        var ticket = CreateTicket();

        Assert.Equal(TicketStatus.New, ticket.Status);
        Assert.Single(ticket.History);
        Assert.Null(ticket.History[0].FromStatus);
        Assert.Equal(TicketStatus.New, ticket.History[0].ToStatus);
    }

    [Fact]
    public void Assign_FromNew_SetsAssigned()
    {
        var ticket = CreateTicket();
        var assigneeId = Guid.NewGuid();

        ticket.Assign(assigneeId, Guid.NewGuid(), Now.AddMinutes(1));

        Assert.Equal(TicketStatus.Assigned, ticket.Status);
        Assert.Equal(assigneeId, ticket.AssigneeId);
    }

    [Fact]
    public void Assign_FromClosed_ThrowsInvalidOperation()
    {
        var ticket = ResolvedTicket();
        ticket.Close(Guid.NewGuid(), Now.AddMinutes(3));

        Assert.Throws<InvalidOperationException>(() => ticket.Assign(Guid.NewGuid(), Guid.NewGuid(), Now.AddMinutes(4)));
    }

    [Fact]
    public void Start_FromNew_ThrowsInvalidOperation()
    {
        var ticket = CreateTicket();

        Assert.Throws<InvalidOperationException>(() => ticket.Start(Guid.NewGuid(), Now.AddMinutes(1)));
    }

    [Fact]
    public void Resolve_WithoutNote_ThrowsArgumentException()
    {
        var ticket = CreateTicket();

        Assert.Throws<ArgumentException>(() => ticket.Resolve(" ", Guid.NewGuid(), Now.AddMinutes(1)));
    }

    [Fact]
    public void Resolve_FromInProgress_SetsResolvedAndTime()
    {
        var ticket = InProgressTicket();
        var resolvedAt = Now.AddMinutes(4);

        ticket.Resolve("Đã thay linh kiện.", Guid.NewGuid(), resolvedAt);

        Assert.Equal(TicketStatus.Resolved, ticket.Status);
        Assert.Equal(resolvedAt, ticket.ResolvedAtUtc);
    }

    [Fact]
    public void Close_FromResolved_SetsClosed()
    {
        var ticket = ResolvedTicket();

        ticket.Close(Guid.NewGuid(), Now.AddMinutes(4));

        Assert.Equal(TicketStatus.Closed, ticket.Status);
    }

    [Fact]
    public void Reject_WithoutReason_ThrowsArgumentException()
    {
        var ticket = CreateTicket();

        Assert.Throws<ArgumentException>(() => ticket.Reject("", Guid.NewGuid(), Now.AddMinutes(1)));
    }

    [Fact]
    public void Cancel_FromInProgress_ThrowsInvalidOperation()
    {
        var ticket = InProgressTicket();

        Assert.Throws<InvalidOperationException>(() => ticket.Cancel(Guid.NewGuid(), Now.AddMinutes(3)));
    }

    [Fact]
    public void Reopen_FromResolved_ResetsDueAndIncrementsCount()
    {
        var ticket = InProgressTicket(dueAtUtc: Now.AddMinutes(1));
        ticket.MarkOverdue(Now.AddMinutes(2));
        ticket.Resolve("Đã sửa.", Guid.NewGuid(), Now.AddMinutes(3));
        var newDueUtc = Now.AddHours(4);

        ticket.Reopen("Lỗi vẫn còn.", Guid.NewGuid(), Now.AddMinutes(4), newDueUtc);

        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Equal(newDueUtc, ticket.DueAtUtc);
        Assert.Equal(1, ticket.ReopenCount);
        Assert.False(ticket.IsOverdue);
        Assert.Null(ticket.OverdueAtUtc);
        Assert.Null(ticket.ResolvedAtUtc);
    }

    [Fact]
    public void Reopen_ThirdTime_ThrowsInvalidOperation()
    {
        var ticket = InProgressTicket();
        for (var i = 0; i < 2; i++)
        {
            ticket.Resolve("Đã xử lý.", Guid.NewGuid(), Now.AddMinutes(2 + i * 2));
            ticket.Reopen("Cần xử lý lại.", Guid.NewGuid(), Now.AddMinutes(3 + i * 2), Now.AddDays(1 + i));
        }
        ticket.Resolve("Đã xử lý lần nữa.", Guid.NewGuid(), Now.AddMinutes(6));

        Assert.Throws<InvalidOperationException>(() => ticket.Reopen("Mở lại lần ba.", Guid.NewGuid(), Now.AddMinutes(7), Now.AddDays(3)));
    }

    [Fact]
    public void Reopen_FromAssigned_ThrowsInvalidOperation()
    {
        var ticket = CreateTicket();
        ticket.Assign(Guid.NewGuid(), Guid.NewGuid(), Now.AddMinutes(1));

        Assert.Throws<InvalidOperationException>(() => ticket.Reopen("Lý do", Guid.NewGuid(), Now.AddMinutes(2), Now.AddDays(1)));
    }

    [Fact]
    public void MarkOverdue_WhenPastDueAndOpen_SetsFlag()
    {
        var ticket = CreateTicket(dueAtUtc: Now.AddMinutes(1));

        var changed = ticket.MarkOverdue(Now.AddMinutes(2));

        Assert.True(changed);
        Assert.True(ticket.IsOverdue);
        Assert.Equal(Now.AddMinutes(2), ticket.OverdueAtUtc);
    }

    [Fact]
    public void MarkOverdue_WhenResolved_DoesNothing()
    {
        var ticket = InProgressTicket(dueAtUtc: Now.AddMinutes(1));
        ticket.Resolve("Đã xử lý.", Guid.NewGuid(), Now.AddMinutes(2));

        var changed = ticket.MarkOverdue(Now.AddMinutes(3));

        Assert.False(changed);
        Assert.False(ticket.IsOverdue);
    }

    [Fact]
    public void MarkOverdue_CalledTwice_ReturnsFalseSecondTime()
    {
        var ticket = CreateTicket(dueAtUtc: Now.AddMinutes(1));
        var first = ticket.MarkOverdue(Now.AddMinutes(2));

        var second = ticket.MarkOverdue(Now.AddMinutes(3));

        Assert.True(first);
        Assert.False(second);
        Assert.Equal(Now.AddMinutes(2), ticket.OverdueAtUtc);
    }

    [Fact]
    public void MarkOverdue_BeforeDue_DoesNothing()
    {
        var ticket = CreateTicket(dueAtUtc: Now.AddMinutes(2));

        var changed = ticket.MarkOverdue(Now.AddMinutes(1));

        Assert.False(changed);
        Assert.False(ticket.IsOverdue);
    }

    private static Ticket CreateTicket(string title = "Máy không khởi động", DateTime? dueAtUtc = null)
    {
        return Ticket.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            IssueCategory.Hardware,
            Priority.Normal,
            title,
            "Máy báo lỗi khi khởi động.",
            Now,
            dueAtUtc ?? Now.AddDays(1));
    }

    private static Ticket InProgressTicket(DateTime? dueAtUtc = null)
    {
        var ticket = CreateTicket(dueAtUtc: dueAtUtc);
        ticket.Assign(Guid.NewGuid(), Guid.NewGuid(), Now.AddMinutes(1));
        ticket.Start(Guid.NewGuid(), Now.AddMinutes(2));
        return ticket;
    }

    private static Ticket ResolvedTicket()
    {
        var ticket = InProgressTicket();
        ticket.Resolve("Đã xử lý.", Guid.NewGuid(), Now.AddMinutes(3));
        return ticket;
    }
}
