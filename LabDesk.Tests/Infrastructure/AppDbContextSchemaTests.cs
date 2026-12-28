using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LabDesk.Tests.Infrastructure;

public sealed class AppDbContextSchemaTests
{
    [Fact]
    public async Task BusinessSchema_UsesExpectedTablesAndIndexes_AndFiltersOpenTickets()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        Assert.Equal("labs", db.Model.FindEntityType(typeof(Lab))!.GetTableName());
        Assert.Equal("machines", db.Model.FindEntityType(typeof(Machine))!.GetTableName());
        Assert.Equal("tickets", db.Model.FindEntityType(typeof(Ticket))!.GetTableName());
        Assert.Equal("ticket_histories", db.Model.FindEntityType(typeof(TicketHistory))!.GetTableName());
        Assert.Equal("refresh_tokens", db.Model.FindEntityType(typeof(RefreshToken))!.GetTableName());

        var ticketType = db.Model.FindEntityType(typeof(Ticket))!;
        Assert.Contains(ticketType.GetIndexes(), index => index.IsUnique &&
            index.Properties.Select(property => property.Name).SequenceEqual([nameof(Ticket.Code)]));
        Assert.Contains(ticketType.GetIndexes(), index => !index.IsUnique &&
            index.Properties.Select(property => property.Name).SequenceEqual([nameof(Ticket.Status), nameof(Ticket.DueAtUtc)]));
        Assert.Contains(ticketType.GetIndexes(), index => index.IsUnique &&
            index.Properties.Select(property => property.Name).SequenceEqual([nameof(Ticket.MachineId), nameof(Ticket.Category)]) &&
            index.GetFilter()!.Contains("InProgress", StringComparison.Ordinal));
        Assert.Equal(typeof(string), ticketType.FindProperty(nameof(Ticket.Status))!.GetProviderClrType());
        Assert.Equal(typeof(string), ticketType.FindProperty(nameof(Ticket.Category))!.GetProviderClrType());

        var lab = Lab.Create("Schema test lab", "Test");
        var machine = Machine.Create("SCHEMA-01", lab.Id);
        db.Labs.Add(lab);
        db.Machines.Add(machine);
        await db.SaveChangesAsync();

        var now = new DateTime(2026, 12, 28, 8, 0, 0, DateTimeKind.Utc);
        var closed = Ticket.Create(machine.Id, Guid.NewGuid(), IssueCategory.Hardware, Priority.Normal,
            "Closed ticket", "Already closed", now, now.AddHours(12));
        closed.Assign(Guid.NewGuid(), Guid.NewGuid(), now.AddMinutes(1));
        closed.Start(Guid.NewGuid(), now.AddMinutes(2));
        closed.Resolve("Fixed", Guid.NewGuid(), now.AddMinutes(3));
        closed.Close(Guid.NewGuid(), now.AddMinutes(4));
        db.Tickets.Add(closed);
        await db.SaveChangesAsync();

        var open = Ticket.Create(machine.Id, Guid.NewGuid(), IssueCategory.Hardware, Priority.Normal,
            "Open ticket", "Still open", now, now.AddHours(12));
        db.Tickets.Add(open);
        await db.SaveChangesAsync();

        var duplicateOpen = Ticket.Create(machine.Id, Guid.NewGuid(), IssueCategory.Hardware, Priority.High,
            "Duplicate open ticket", "Should be rejected by index", now, now.AddHours(24));
        db.Tickets.Add(duplicateOpen);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.Entry(duplicateOpen).State = EntityState.Detached;

        var labType = db.Model.FindEntityType(typeof(Lab))!;
        var machineType = db.Model.FindEntityType(typeof(Machine))!;
        var tokenType = db.Model.FindEntityType(typeof(RefreshToken))!;
        Assert.Contains(labType.GetIndexes(), index => index.IsUnique && index.Properties.Single().Name == nameof(Lab.Name));
        Assert.Contains(machineType.GetIndexes(), index => index.IsUnique && index.Properties.Single().Name == nameof(Machine.Code));
        Assert.Contains(tokenType.GetIndexes(), index => index.IsUnique && index.Properties.Single().Name == nameof(RefreshToken.TokenHash));
    }
}
