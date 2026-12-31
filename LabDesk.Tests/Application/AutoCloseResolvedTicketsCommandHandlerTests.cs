using FluentAssertions;
using LabDesk.Application.Tickets;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;
using LabDesk.Infrastructure.Persistence.Repositories;
using LabDesk.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace LabDesk.Tests.Application;

public sealed class AutoCloseResolvedTicketsCommandHandlerTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan CloseAfter = TimeSpan.FromDays(7);
    private readonly Mock<ITicketRepository> _tickets = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<ITicketEventPublisher> _events = new();
    private readonly ManualClock _clock = new(new DateTimeOffset(NowUtc));

    [Fact]
    public async Task HandleAsync_WhenCandidatesExist_ClosesSavesAndPublishes()
    {
        var ticket = CreateResolvedTicket(Guid.NewGuid(), NowUtc.AddDays(-8));
        _tickets.Setup(x => x.GetResolvedBeforeAsync(NowUtc - CloseAfter, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { ticket });
        var handler = new AutoCloseResolvedTicketsCommandHandler(
            _tickets.Object, _unitOfWork.Object, _events.Object, _clock);

        var result = await handler.HandleAsync(new AutoCloseResolvedTicketsCommand(CloseAfter));

        result.Should().Be(1);
        ticket.Status.Should().Be(TicketStatus.Closed);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _events.Verify(x => x.PublishAsync(
            It.Is<TicketEvent>(e => e.OldStatus == TicketStatus.Resolved && e.NewStatus == TicketStatus.Closed),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_WhenNoCandidates_DoesNotSave()
    {
        _tickets.Setup(x => x.GetResolvedBeforeAsync(NowUtc - CloseAfter, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Ticket>());
        var handler = new AutoCloseResolvedTicketsCommandHandler(
            _tickets.Object, _unitOfWork.Object, _events.Object, _clock);

        var result = await handler.HandleAsync(new AutoCloseResolvedTicketsCommand(CloseAfter));

        result.Should().Be(0);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WithDatabase_ClosesOnlyOldTicketsAndSavesHistory()
    {
        await using var sqlite = await SqliteDb.CreateAsync();
        var db = sqlite.Context;
        var lab = Lab.Create("Auto close lab", "Test");
        var machine = Machine.Create("PC-CLOSE-01", lab.Id);
        var oldTicket = CreateResolvedTicket(machine.Id, NowUtc.AddDays(-8));
        var recentTicket = CreateResolvedTicket(machine.Id, NowUtc.AddDays(-6));
        db.Labs.Add(lab);
        db.Machines.Add(machine);
        db.Tickets.AddRange(oldTicket, recentTicket);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var handler = new AutoCloseResolvedTicketsCommandHandler(
            new TicketRepository(db), db, _events.Object, _clock);

        var result = await handler.HandleAsync(new AutoCloseResolvedTicketsCommand(CloseAfter));

        result.Should().Be(1);
        db.ChangeTracker.Clear();
        var saved = await db.Tickets.Include(x => x.History).ToListAsync();
        var closed = saved.Single(x => x.Id == oldTicket.Id);
        closed.Status.Should().Be(TicketStatus.Closed);
        closed.History.Should().ContainSingle(x => x.ToStatus == TicketStatus.Closed);
        saved.Single(x => x.Id == recentTicket.Id).Status.Should().Be(TicketStatus.Resolved);
    }

    private static Ticket CreateResolvedTicket(Guid machineId, DateTime resolvedAtUtc)
    {
        var createdAtUtc = resolvedAtUtc.AddHours(-3);
        var technicianId = Guid.NewGuid();
        var ticket = Ticket.Create(
            machineId, Guid.NewGuid(), IssueCategory.Hardware, Priority.Normal,
            "Auto close", "Description", createdAtUtc, createdAtUtc.AddDays(3));
        ticket.Assign(technicianId, technicianId, createdAtUtc.AddHours(1));
        ticket.Start(technicianId, createdAtUtc.AddHours(2));
        ticket.Resolve("Fixed", technicianId, resolvedAtUtc);
        return ticket;
    }
}
