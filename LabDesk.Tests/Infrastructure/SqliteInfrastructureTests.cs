
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Queries;
using LabDesk.Infrastructure.Persistence.Repositories;
using LabDesk.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace LabDesk.Tests.Infrastructure;

public sealed class SqliteInfrastructureTests
{
    [Fact]
    public async Task SaveChangesAsync_RejectsDuplicateMachineCode()
    {
        await using var sqlite = await SqliteDb.CreateAsync();
        var db = sqlite.Context;

        var lab = Lab.Create("Unique index lab", "Test");
        var firstMachine = Machine.Create("PC-TEST-01", lab.Id);
        var duplicateMachine = Machine.Create("PC-TEST-01", lab.Id);

        db.Labs.Add(lab);
        db.Machines.Add(firstMachine);
        await db.SaveChangesAsync();

        db.Machines.Add(duplicateMachine);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => db.SaveChangesAsync());
    }

    [Fact]
    public async Task ListAsync_PaginatesWithoutDuplicatesOrMissingTickets()
    {
        await using var sqlite = await SqliteDb.CreateAsync();
        var db = sqlite.Context;

        var lab = Lab.Create("Pagination lab", "Test");

        var machines = Enumerable.Range(1, 5)
            .Select(index => Machine.Create(
                $"PC-PAGE-{index:00}", lab.Id))
            .ToArray();

        db.Labs.Add(lab);
        db.Machines.AddRange(machines);
        await db.SaveChangesAsync();

        var reporterId = Guid.NewGuid();
        var baseTime = new DateTime(
            2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

        var tickets = Enumerable.Range(0, 5)
            .Select(index => Ticket.Create(
                machines[index].Id,
                reporterId,
                IssueCategory.Hardware,
                Priority.Normal,
                $"Ticket {index + 1}",
                "Pagination test",
                baseTime.AddDays(index),
                baseTime.AddDays(index + 1)))
            .ToArray();

        db.Tickets.AddRange(tickets);
        await db.SaveChangesAsync();

        var repository = new TicketRepository(db);

        var page1 = await repository.ListAsync(
            new TicketQueryFilter(
                TicketAccessScope.All,
                null, null, null, null,
                1, 2));

        var page2 = await repository.ListAsync(
            new TicketQueryFilter(
                TicketAccessScope.All,
                null, null, null, null,
                2, 2));

        var page3 = await repository.ListAsync(
            new TicketQueryFilter(
                TicketAccessScope.All,
                null, null, null, null,
                3, 2));

        Assert.Equal(5, page1.TotalCount);
        Assert.Equal(5, page2.TotalCount);
        Assert.Equal(5, page3.TotalCount);

        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(2, page2.Items.Count);
        Assert.Single(page3.Items);

        Assert.Equal(
            new[] { tickets[4].Id, tickets[3].Id },
            page1.Items.Select(ticket => ticket.Id));

        Assert.Equal(
            new[] { tickets[2].Id, tickets[1].Id },
            page2.Items.Select(ticket => ticket.Id));

        Assert.Equal(
            new[] { tickets[0].Id },
            page3.Items.Select(ticket => ticket.Id));

        var allIds = page1.Items
            .Concat(page2.Items)
            .Concat(page3.Items)
            .Select(ticket => ticket.Id)
            .ToArray();

        Assert.Equal(5, allIds.Length);
        Assert.Equal(5, allIds.Distinct().Count());
    }
}
