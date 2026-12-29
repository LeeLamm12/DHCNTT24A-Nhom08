using FluentAssertions;
using LabDesk.Application.Abstractions;
using LabDesk.Application.Common;
using LabDesk.Application.Tickets;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;
using LabDesk.Domain.Queries;
using LabDesk.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace LabDesk.Tests.Application;

public sealed class TicketUseCaseTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 11, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task CreateTicket_WhenMachineRetired_ThrowsAndNeverSaves()
    {
        var f = new Fixture();
        var machine = Machine.Create("PC-01", Guid.NewGuid());
        machine.Retire();
        f.Machines.Setup(x => x.GetByIdAsync(machine.Id, It.IsAny<CancellationToken>())).ReturnsAsync(machine);

        var act = () => f.CreateHandler().HandleAsync(f.CreateCommand(machine.Id));

        await act.Should().ThrowAsync<BusinessRuleException>();
        f.Tickets.Verify(x => x.Add(It.IsAny<Ticket>()), Times.Never);
        f.UnitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateTicket_WhenDuplicateOpen_ThrowsConflictAndNeverSaves()
    {
        var f = new Fixture();
        var machine = f.SetupActiveMachine();
        f.Tickets.Setup(x => x.CountOpenByReporterAsync(f.User.UserId, It.IsAny<CancellationToken>())).ReturnsAsync(0);
        f.Tickets.Setup(x => x.ExistsOpenAsync(machine.Id, IssueCategory.Hardware, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var act = () => f.CreateHandler().HandleAsync(f.CreateCommand(machine.Id));

        await act.Should().ThrowAsync<ConflictException>();
        f.Tickets.Verify(x => x.Add(It.IsAny<Ticket>()), Times.Never);
        f.UnitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateTicket_WhenReporterHasFiveOpen_ThrowsBusinessRule()
    {
        var f = new Fixture();
        var machine = f.SetupActiveMachine();
        f.Tickets.Setup(x => x.CountOpenByReporterAsync(f.User.UserId, It.IsAny<CancellationToken>())).ReturnsAsync(5);

        var act = () => f.CreateHandler().HandleAsync(f.CreateCommand(machine.Id));

        await act.Should().ThrowAsync<BusinessRuleException>();
        f.Tickets.Verify(x => x.ExistsOpenAsync(It.IsAny<Guid>(), It.IsAny<IssueCategory>(), It.IsAny<CancellationToken>()), Times.Never);
        f.UnitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateTicket_StudentChoosesHigh_ThrowsBusinessRule()
    {
        var f = new Fixture();
        var machine = f.SetupActiveMachine();
        f.User.Role = Roles.Student;

        var act = () => f.CreateHandler().HandleAsync(f.CreateCommand(machine.Id, Priority.High));

        await act.Should().ThrowAsync<BusinessRuleException>();
        f.Tickets.Verify(x => x.CountOpenByReporterAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        f.UnitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateTicket_Valid_AddsTicketAndSavesOnce()
    {
        var f = new Fixture();
        var machine = f.SetupActiveMachine();
        f.Tickets.Setup(x => x.CountOpenByReporterAsync(f.User.UserId, It.IsAny<CancellationToken>())).ReturnsAsync(0);
        f.Tickets.Setup(x => x.ExistsOpenAsync(machine.Id, IssueCategory.Hardware, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await f.CreateHandler().HandleAsync(f.CreateCommand(machine.Id));

        result.Status.Should().Be(TicketStatus.New);
        result.ReporterId.Should().Be(f.User.UserId);
        f.Tickets.Verify(x => x.Add(It.Is<Ticket>(ticket => ticket.MachineId == machine.Id)), Times.Once);
        f.UnitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        f.Events.Verify(x => x.PublishAsync(It.Is<TicketEvent>(e => e.Type == TicketEventType.Created), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateTicket_Normal_SetsDueAt72Hours()
    {
        var f = new Fixture();
        var machine = f.SetupActiveMachine();
        f.Tickets.Setup(x => x.CountOpenByReporterAsync(f.User.UserId, It.IsAny<CancellationToken>())).ReturnsAsync(0);
        f.Tickets.Setup(x => x.ExistsOpenAsync(machine.Id, IssueCategory.Hardware, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        f.Sla.Setup(x => x.CalculateDueAt(Priority.Normal, NowUtc)).Returns(NowUtc.AddHours(72));

        var result = await f.CreateHandler().HandleAsync(f.CreateCommand(machine.Id));

        result.DueAtUtc.Should().Be(NowUtc.AddHours(72));
        f.Sla.Verify(x => x.CalculateDueAt(Priority.Normal, NowUtc), Times.Once);
    }

    [Fact]
    public async Task ChangeStatus_StartByOtherTechnician_ThrowsForbidden()
    {
        var f = new Fixture();
        f.User.Role = Roles.Technician;
        var ticket = f.CreateTicket(f.User.UserId);

        var act = () => f.ChangeStatusHandler().HandleAsync(
            new ChangeTicketStatusCommand(ticket.Id, TicketStatus.InProgress, null, null));

        await act.Should().ThrowAsync<ForbiddenException>();
        f.UnitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ChangeStatus_StudentCancelsOthersTicket_ThrowsNotFound()
    {
        var f = new Fixture();
        var ticket = f.CreateTicket(Guid.NewGuid());
        f.User.Role = Roles.Student;

        var act = () => f.ChangeStatusHandler().HandleAsync(
            new ChangeTicketStatusCommand(ticket.Id, TicketStatus.Cancelled, null, null));

        await act.Should().ThrowAsync<NotFoundException>();
        f.UnitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ChangeStatus_ReporterCancelsOwnNewTicket_Succeeds()
    {
        var f = new Fixture();
        var ticket = f.CreateTicket(f.User.UserId);
        f.User.Role = Roles.Student;

        var result = await f.ChangeStatusHandler().HandleAsync(
            new ChangeTicketStatusCommand(ticket.Id, TicketStatus.Cancelled, null, null));

        result.Status.Should().Be(TicketStatus.Cancelled);
        f.UnitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        f.Events.Verify(x => x.PublishAsync(It.Is<TicketEvent>(e => e.OldStatus == TicketStatus.New && e.NewStatus == TicketStatus.Cancelled),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ChangeStatus_AssignToNonTechnician_ThrowsBusinessRule()
    {
        var f = new Fixture();
        f.User.Role = Roles.Admin;
        var ticket = f.CreateTicket(Guid.NewGuid());
        var assigneeId = Guid.NewGuid();
        f.Users.Setup(x => x.IsInRoleAsync(assigneeId, Roles.Technician, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var act = () => f.ChangeStatusHandler().HandleAsync(
            new ChangeTicketStatusCommand(ticket.Id, TicketStatus.Assigned, null, assigneeId));

        await act.Should().ThrowAsync<BusinessRuleException>();
        ticket.Status.Should().Be(TicketStatus.New);
        f.UnitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ChangeStatus_InvalidTransition_ThrowsAndNeverSaves()
    {
        var f = new Fixture();
        f.User.Role = Roles.Admin;
        var ticket = f.CreateTicket(f.User.UserId);

        var act = () => f.ChangeStatusHandler().HandleAsync(
            new ChangeTicketStatusCommand(ticket.Id, TicketStatus.Closed, null, null));

        await act.Should().ThrowAsync<InvalidOperationException>();
        f.UnitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ListTickets_AsStudent_OnlyReturnsOwn()
    {
        var f = new Fixture();
        f.User.Role = Roles.Student;
        var ticket = f.CreateTicket(f.User.UserId);
        var filter = new TicketQueryFilter(TicketAccessScope.ForReporter(f.User.UserId), null, null, null, null, 1, 20);
        f.Tickets.Setup(x => x.ListAsync(filter, It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<Ticket>)[ticket], 1));

        var result = await new ListTicketsQueryHandler(f.Tickets.Object, f.User)
            .HandleAsync(new ListTicketsQuery(null, null, null, null, new PageRequest()));

        result.Items.Should().ContainSingle().Which.ReporterId.Should().Be(f.User.UserId);
        f.Tickets.Verify(x => x.ListAsync(filter, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ListTickets_MapsFiltersToUtcAndPreservesAccessScope()
    {
        var f = new Fixture();
        f.User.Role = Roles.Technician;
        var labId = Guid.NewGuid();
        var machineId = Guid.NewGuid();
        var from = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(7));
        var to = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.FromHours(7));
        TicketAccessScope.TryCreateForUser(f.User.Role, f.User.UserId, out var scope).Should().BeTrue();
        var expected = new TicketQueryFilter(scope!, null, null, null, null, 1, 20,
            LabId: labId, MachineId: machineId, CreatedAtFromUtc: from.UtcDateTime, CreatedAtToUtc: to.UtcDateTime);
        f.Tickets.Setup(x => x.ListAsync(expected, It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<Ticket>)Array.Empty<Ticket>(), 0));

        await new ListTicketsQueryHandler(f.Tickets.Object, f.User).HandleAsync(
            new ListTicketsQuery(null, null, null, null, new PageRequest(), LabId: labId, MachineId: machineId, From: from, To: to));

        f.Tickets.Verify(x => x.ListAsync(expected, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ListTickets_InvalidTimeRange_ThrowsArgumentException()
    {
        var f = new Fixture();
        var from = new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);
        var to = from;

        var act = () => new ListTicketsQueryHandler(f.Tickets.Object, f.User).HandleAsync(
            new ListTicketsQuery(null, null, null, null, new PageRequest(), From: from, To: to));

        await act.Should().ThrowAsync<ArgumentException>();
        f.Tickets.Verify(x => x.ListAsync(It.IsAny<TicketQueryFilter>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ChangePriority_Technician_UpdatesPriorityAndDueDate()
    {
        var f = new Fixture();
        f.User.Role = Roles.Technician;
        var ticket = f.CreateTicket(Guid.NewGuid());
        ticket.Assign(f.User.UserId, f.User.UserId, NowUtc.AddMinutes(1));
        f.Sla.Setup(x => x.CalculateDueAt(Priority.Critical, NowUtc)).Returns(NowUtc.AddHours(4));

        var result = await new ChangeTicketPriorityCommandHandler(
            f.Tickets.Object, f.UnitOfWork.Object, f.Sla.Object, f.User, f.Clock)
            .HandleAsync(new ChangeTicketPriorityCommand(ticket.Id, Priority.Critical));

        result.Priority.Should().Be(Priority.Critical);
        result.DueAtUtc.Should().Be(NowUtc.AddHours(4));
        f.UnitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetTicketById_ReporterCannotViewOthersTicket_ThrowsNotFound()
    {
        var f = new Fixture();
        f.User.Role = Roles.Student;
        var ticket = f.CreateTicket(Guid.NewGuid());

        var act = () => new GetTicketByIdQueryHandler(f.Tickets.Object, f.User)
            .HandleAsync(new GetTicketByIdQuery(ticket.Id));

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Theory]
    [InlineData(Roles.Student)]
    [InlineData(Roles.Lecturer)]
    [InlineData(Roles.Technician)]
    [InlineData(Roles.Admin)]
    public async Task GetTicketById_PassesRoleDerivedScopeToRepository(string role)
    {
        var f = new Fixture();
        f.User.Role = role;
        var ticket = f.CreateTicket(Guid.NewGuid());
        TicketAccessScope.TryCreateForUser(role, f.User.UserId, out var expectedScope).Should().BeTrue();
        f.Tickets.Setup(x => x.GetByIdAsync(ticket.Id, expectedScope!, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ticket);

        var result = await new GetTicketByIdQueryHandler(f.Tickets.Object, f.User)
            .HandleAsync(new GetTicketByIdQuery(ticket.Id));

        result.Id.Should().Be(ticket.Id);
        f.Tickets.Verify(x => x.GetByIdAsync(ticket.Id, expectedScope!, It.IsAny<CancellationToken>()), Times.Once);
    }

    private sealed class Fixture
    {
        public Mock<IMachineRepository> Machines { get; } = new();
        public Mock<ITicketRepository> Tickets { get; } = new();
        public Mock<IUnitOfWork> UnitOfWork { get; } = new();
        public Mock<ISlaPolicy> Sla { get; } = new();
        public Mock<IUserDirectory> Users { get; } = new();
        public Mock<ITicketEventPublisher> Events { get; } = new();
        public FakeCurrentUser User { get; } = new() { UserId = Guid.NewGuid(), Role = Roles.Lecturer };
        public ManualClock Clock { get; } = new(new DateTimeOffset(NowUtc, TimeSpan.Zero));

        public Fixture()
        {
            Sla.Setup(x => x.CalculateDueAt(It.IsAny<Priority>(), It.IsAny<DateTime>()))
                .Returns((Priority _, DateTime fromUtc) => fromUtc.AddHours(72));
            Events.Setup(x => x.PublishAsync(It.IsAny<TicketEvent>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            UnitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        }

        public Machine SetupActiveMachine()
        {
            var machine = Machine.Create("PC-01", Guid.NewGuid());
            Machines.Setup(x => x.GetByIdAsync(machine.Id, It.IsAny<CancellationToken>())).ReturnsAsync(machine);
            return machine;
        }

        public Ticket CreateTicket(Guid reporterId, Priority priority = Priority.Normal)
        {
            var ticket = Ticket.Create(Guid.NewGuid(), reporterId, IssueCategory.Hardware, priority,
                "Screen issue", "The screen is blank", NowUtc, NowUtc.AddHours(72));
            Tickets.Setup(x => x.GetByIdAsync(ticket.Id, It.IsAny<CancellationToken>())).ReturnsAsync(ticket);
            return ticket;
        }

        public CreateTicketCommand CreateCommand(Guid machineId, Priority priority = Priority.Normal) =>
            new(machineId, IssueCategory.Hardware, priority, "Screen issue", "The screen is blank");

        public CreateTicketCommandHandler CreateHandler() => new(
            Machines.Object, Tickets.Object, UnitOfWork.Object, Sla.Object, User, Events.Object, Clock,
            NullLogger<CreateTicketCommandHandler>.Instance);

        public ChangeTicketStatusCommandHandler ChangeStatusHandler() => new(
            Tickets.Object, UnitOfWork.Object, Sla.Object, User, Users.Object, Events.Object, Clock);
    }
}
