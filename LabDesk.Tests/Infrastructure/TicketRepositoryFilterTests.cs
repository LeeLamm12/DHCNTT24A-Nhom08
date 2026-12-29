using FluentAssertions;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Queries;
using LabDesk.Infrastructure.Persistence;
using LabDesk.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LabDesk.Tests.Infrastructure;

public sealed class TicketRepositoryFilterTests
{
    private static readonly DateTime FromUtc = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ToUtc = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ListAsync_FiltersInDatabaseBeforeCountAndPaging()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var reporterId = Guid.NewGuid();
        var otherReporterId = Guid.NewGuid();
        var technicianId = Guid.NewGuid();
        var labA = Lab.Create("Lab A", "Floor A");
        var labB = Lab.Create("Lab B", "Floor B");
        var machineA = Machine.Create("PC-FILTER-A", labA.Id);
        var machineA2 = Machine.Create("PC-FILTER-A2", labA.Id);
        var machineB = Machine.Create("PC-FILTER-B", labB.Id);
        db.AddRange(labA, labB, machineA, machineA2, machineB);
        await db.SaveChangesAsync();

        var before = AddTicket(db, machineA.Id, reporterId, FromUtc.AddTicks(-1), "before", IssueCategory.Hardware);
        var atFrom = AddTicket(db, machineA.Id, reporterId, FromUtc, "from inclusive", IssueCategory.Software);
        var middle = AddTicket(db, machineA2.Id, reporterId, FromUtc.AddDays(5), "middle", IssueCategory.Hardware);
        var atTo = AddTicket(db, machineA.Id, reporterId, ToUtc, "to exclusive", IssueCategory.Network);
        var otherLab = AddTicket(db, machineB.Id, otherReporterId, FromUtc.AddDays(6), "other lab", IssueCategory.Hardware);
        var assigned = AddTicket(db, machineA.Id, otherReporterId, FromUtc.AddDays(7), "assigned", IssueCategory.Peripheral);
        assigned.Assign(technicianId, technicianId, FromUtc.AddDays(7).AddMinutes(1));
        var assignedToOtherTechnician = AddTicket(db, machineA.Id, otherReporterId, FromUtc.AddDays(8),
            "assigned to other technician", IssueCategory.Other);
        assignedToOtherTechnician.Assign(Guid.NewGuid(), Guid.NewGuid(), FromUtc.AddDays(8).AddMinutes(1));
        await db.SaveChangesAsync();

        var repository = new TicketRepository(db);
        var labResult = await repository.ListAsync(new TicketQueryFilter(TicketAccessScope.All, null, null, null, null,
            1, 20, LabId: labA.Id));
        labResult.Items.Select(ticket => ticket.Id).Should().BeEquivalentTo(new[]
        {
            before.Id, atFrom.Id, middle.Id, atTo.Id, assigned.Id, assignedToOtherTechnician.Id
        });

        var machineResult = await repository.ListAsync(new TicketQueryFilter(TicketAccessScope.All, null, null, null, null,
            1, 20, MachineId: machineA.Id));
        machineResult.Items.Select(ticket => ticket.Id).Should().BeEquivalentTo(new[]
        {
            before.Id, atFrom.Id, atTo.Id, assigned.Id, assignedToOtherTechnician.Id
        });

        var offsetFrom = new DateTimeOffset(2026, 12, 1, 7, 0, 0, TimeSpan.FromHours(7));
        var offsetTo = new DateTimeOffset(2027, 1, 1, 7, 0, 0, TimeSpan.FromHours(7));
        var rangeFilter = new TicketQueryFilter(TicketAccessScope.All, null, null, null, null, 1, 1,
            LabId: labA.Id, CreatedAtFromUtc: offsetFrom.UtcDateTime, CreatedAtToUtc: offsetTo.UtcDateTime);
        var range = await repository.ListAsync(rangeFilter);
        range.TotalCount.Should().Be(4);
        range.Items.Should().ContainSingle();
        range.Items[0].Id.Should().Be(assignedToOtherTechnician.Id);

        var fromOnly = await repository.ListAsync(new TicketQueryFilter(TicketAccessScope.All, null, null, null, null,
            1, 20, CreatedAtFromUtc: FromUtc));
        fromOnly.Items.Should().Contain(ticket => ticket.Id == atFrom.Id);
        fromOnly.Items.Should().NotContain(ticket => ticket.Id == before.Id);
        var toOnly = await repository.ListAsync(new TicketQueryFilter(TicketAccessScope.All, null, null, null, null,
            1, 20, CreatedAtToUtc: ToUtc));
        toOnly.Items.Should().NotContain(ticket => ticket.Id == atTo.Id);

        var reporterScoped = await repository.ListAsync(new TicketQueryFilter(TicketAccessScope.ForReporter(reporterId), null,
            null, null, null, 1, 20, LabId: labA.Id, CreatedAtFromUtc: FromUtc, CreatedAtToUtc: ToUtc));
        reporterScoped.TotalCount.Should().Be(2);
        reporterScoped.Items.Select(ticket => ticket.Id).Should().BeEquivalentTo(new[] { atFrom.Id, middle.Id });

        var technicianScoped = await repository.ListAsync(new TicketQueryFilter(TicketAccessScope.ForTechnician(technicianId),
            null, null, null, null, 1, 20, LabId: labA.Id, MachineId: machineA.Id,
            CreatedAtFromUtc: FromUtc, CreatedAtToUtc: ToUtc));
        technicianScoped.TotalCount.Should().Be(2);
        technicianScoped.Items.Select(ticket => ticket.Id).Should().BeEquivalentTo(new[] { atFrom.Id, assigned.Id });
        technicianScoped.Items.Should().Contain(ticket => ticket.Id == assigned.Id);
        technicianScoped.Items.Should().NotContain(ticket => ticket.Id == assignedToOtherTechnician.Id);
    }

    private static Ticket AddTicket(AppDbContext db, Guid machineId, Guid reporterId, DateTime createdAtUtc, string title,
        IssueCategory category)
    {
        var ticket = Ticket.Create(machineId, reporterId, category, Priority.Normal,
            title, "Filter test", createdAtUtc, createdAtUtc.AddDays(2));
        db.Tickets.Add(ticket);
        return ticket;
    }
}
