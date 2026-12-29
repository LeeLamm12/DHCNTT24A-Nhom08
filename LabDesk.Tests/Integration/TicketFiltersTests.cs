using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.Application.Common;
using LabDesk.Application.Tickets;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Infrastructure.Persistence;
using LabDesk.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace LabDesk.Tests.Integration;

public sealed class TicketFiltersTests
{
    [Fact]
    public async Task ListTickets_FiltersByLabMachineAndOffsetRange()
    {
        await using var host = await CreateAdminHostAsync();
        var reporterId = Guid.NewGuid();
        var nowUtc = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var (labId, machineId, otherMachineId) = await SeedMachinesAsync(host);
        await SeedTicketAsync(host, machineId, reporterId, nowUtc, "at from", IssueCategory.Hardware);
        await SeedTicketAsync(host, machineId, reporterId, nowUtc.AddDays(10), "in range", IssueCategory.Software);
        await SeedTicketAsync(host, machineId, reporterId, new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc), "at to", IssueCategory.Network);
        await SeedTicketAsync(host, otherMachineId, reporterId, nowUtc.AddDays(10), "other machine", IssueCategory.Hardware);

        using var response = await host.Client.GetAsync(
            $"/api/tickets?labId={labId}&machineId={machineId}&from=2026-12-01T07:00:00%2B07:00&to=2027-01-01T07:00:00%2B07:00&page=1&pageSize=1");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<PagedResult<TicketSummaryDto>>();
        page.Should().NotBeNull();
        page!.TotalCount.Should().Be(2);
        page.Items.Should().ContainSingle();
        page.Items[0].Title.Should().Be("in range");
    }

    [Fact]
    public async Task ListTickets_FromNotBeforeTo_ReturnsBadRequest()
    {
        await using var host = await CreateAdminHostAsync();

        using var response = await host.Client.GetAsync(
            "/api/tickets?from=2026-12-02T00:00:00Z&to=2026-12-01T00:00:00Z");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private static async Task<IdentityApiTestHost> CreateAdminHostAsync()
    {
        var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        const string email = "ticket-filter-admin@example.com";
        var password = IdentityApiTestHost.NewPassword();
        await host.CreateIdentityUserAsync(email, password, "Filter Admin", Roles.Admin);
        await host.AuthenticateAsync(email, password);
        return host;
    }

    private static async Task<(Guid LabId, Guid MachineId, Guid OtherMachineId)> SeedMachinesAsync(IdentityApiTestHost host)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var lab = Lab.Create("Filter lab", "Floor 1");
        var otherLab = Lab.Create("Other filter lab", "Floor 2");
        var machine = Machine.Create("PC-FILT-1", lab.Id);
        var otherMachine = Machine.Create("PC-FILT-2", otherLab.Id);
        db.AddRange(lab, otherLab, machine, otherMachine);
        await db.SaveChangesAsync();
        return (lab.Id, machine.Id, otherMachine.Id);
    }

    private static async Task SeedTicketAsync(IdentityApiTestHost host, Guid machineId, Guid reporterId, DateTime createdAtUtc,
        string title, IssueCategory category)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Tickets.Add(Ticket.Create(machineId, reporterId, category, Priority.Normal,
            title, "API filter test", createdAtUtc, createdAtUtc.AddDays(2)));
        await db.SaveChangesAsync();
    }
}
