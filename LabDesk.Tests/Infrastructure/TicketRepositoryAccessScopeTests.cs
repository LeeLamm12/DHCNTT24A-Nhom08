using FluentAssertions;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Queries;
using LabDesk.Infrastructure.Persistence;
using LabDesk.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LabDesk.Tests.Infrastructure;

public sealed class TicketRepositoryAccessScopeTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 29, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Scopes_FilterListCountPagingAndIdLookupInDatabase()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var reporterId = Guid.NewGuid();
        var otherReporterId = Guid.NewGuid();
        var technicianId = Guid.NewGuid();
        var otherTechnicianId = Guid.NewGuid();
        var ownOld = await AddTicketAsync(db, reporterId, "Reporter old");
        var ownNew = await AddTicketAsync(db, reporterId, "Reporter new");
        var otherNew = await AddTicketAsync(db, otherReporterId, "Other reporter new");
        var assignedToTech = await AddTicketAsync(db, otherReporterId, "Assigned to technician");
        assignedToTech.Assign(technicianId, technicianId, NowUtc.AddMinutes(1));
        var assignedToOtherTech = await AddTicketAsync(db, otherReporterId, "Assigned elsewhere");
        assignedToOtherTech.Assign(otherTechnicianId, otherTechnicianId, NowUtc.AddMinutes(1));
        await db.SaveChangesAsync();

        var repository = new TicketRepository(db);
        var reporterScope = TicketAccessScope.ForReporter(reporterId);
        var technicianScope = TicketAccessScope.ForTechnician(technicianId);

        (await repository.GetByIdAsync(ownNew.Id, reporterScope))!.Id.Should().Be(ownNew.Id);
        (await repository.GetByIdAsync(otherNew.Id, reporterScope)).Should().BeNull();
        (await repository.GetByIdAsync(assignedToTech.Id, technicianScope))!.Id.Should().Be(assignedToTech.Id);
        (await repository.GetByIdAsync(ownNew.Id, technicianScope))!.Id.Should().Be(ownNew.Id);
        (await repository.GetByIdAsync(assignedToOtherTech.Id, technicianScope)).Should().BeNull();
        (await repository.GetByIdAsync(Guid.NewGuid(), technicianScope)).Should().BeNull();

        var (reporterItems, reporterCount) = await repository.ListAsync(new TicketQueryFilter(
            reporterScope, null, null, null, null, 2, 1));
        reporterCount.Should().Be(2);
        reporterItems.Should().ContainSingle();
        Assert.Contains(reporterItems[0].Id, new[] { ownOld.Id, ownNew.Id });

        var (technicianItems, technicianCount) = await repository.ListAsync(new TicketQueryFilter(
            technicianScope, null, null, null, null, 1, 20));
        technicianCount.Should().Be(4);
        technicianItems.Select(ticket => ticket.Id).Should().BeEquivalentTo(new[]
        {
            ownOld.Id, ownNew.Id, otherNew.Id, assignedToTech.Id
        });

        var (allItems, allCount) = await repository.ListAsync(new TicketQueryFilter(
            TicketAccessScope.All, null, null, null, null, 1, 20));
        allCount.Should().Be(5);
        allItems.Should().Contain(ticket => ticket.Id == assignedToOtherTech.Id);
    }

    private static async Task<Ticket> AddTicketAsync(AppDbContext db, Guid reporterId, string title)
    {
        var lab = Lab.Create($"Lab {Guid.NewGuid():N}", "Test floor");
        var machine = Machine.Create($"PC-{Guid.NewGuid():N}"[..12], lab.Id);
        db.Labs.Add(lab);
        db.Machines.Add(machine);

        var ticket = Ticket.Create(machine.Id, reporterId, IssueCategory.Hardware, Priority.Normal,
            title, "Scope test ticket", NowUtc, NowUtc.AddHours(24));
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync();
        return ticket;
    }
}
