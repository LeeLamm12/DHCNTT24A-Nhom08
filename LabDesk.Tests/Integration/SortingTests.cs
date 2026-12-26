using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.Application.Common;
using LabDesk.Application.Labs;
using LabDesk.Application.Tickets;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Infrastructure.Persistence;
using LabDesk.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace LabDesk.Tests.Integration;

public sealed class SortingTests
{
    [Fact]
    public async Task ListTickets_SortByPriority_ReturnsLowToCriticalAndDescending()
    {
        // Arrange
        await using var host = await CreateAuthenticatedAdminHostAsync();
        var machineId = await SeedLabsAndMachineAsync(host, "Lab Sort");
        var nowUtc = host.Clock.GetUtcNow().UtcDateTime;
        await SeedTicketAsync(host, machineId, IssueCategory.Hardware, Priority.High, "High ticket", nowUtc);
        await SeedTicketAsync(host, machineId, IssueCategory.Software, Priority.Low, "Low ticket", nowUtc);
        await SeedTicketAsync(host, machineId, IssueCategory.Network, Priority.Critical, "Critical ticket", nowUtc);
        await SeedTicketAsync(host, machineId, IssueCategory.Other, Priority.Normal, "Normal ticket", nowUtc);

        // Act
        using var ascResponse = await host.Client.GetAsync("/api/tickets?sortBy=Priority&descending=false");
        using var descResponse = await host.Client.GetAsync("/api/tickets?sortBy=Priority&descending=true");

        // Assert
        ascResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var ascPage = await ascResponse.Content.ReadFromJsonAsync<PagedResult<TicketSummaryDto>>();
        ascPage.Should().NotBeNull();
        ascPage!.Items.Select(item => item.Priority)
            .Should().Equal(Priority.Low, Priority.Normal, Priority.High, Priority.Critical);

        descResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var descPage = await descResponse.Content.ReadFromJsonAsync<PagedResult<TicketSummaryDto>>();
        descPage.Should().NotBeNull();
        descPage!.Items.Select(item => item.Priority)
            .Should().Equal(Priority.Critical, Priority.High, Priority.Normal, Priority.Low);
    }

    [Fact]
    public async Task ListLabs_SortByNameDescending_ReturnsDescendingOrder()
    {
        // Arrange
        await using var host = await CreateAuthenticatedAdminHostAsync();
        await SeedLabsAndMachineAsync(host, "Lab A", "Lab C", "Lab B");

        // Act
        using var response = await host.Client.GetAsync("/api/labs?sortBy=Name&descending=true");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<PagedResult<LabDto>>();
        page.Should().NotBeNull();
        page!.Items.Select(item => item.Name).Should().Equal("Lab C", "Lab B", "Lab A");
    }

    [Fact]
    public async Task ListTickets_InvalidSortBy_ReturnsBadRequest()
    {
        // Arrange
        await using var host = await CreateAuthenticatedAdminHostAsync();

        // Act
        using var numericResponse = await host.Client.GetAsync("/api/tickets?sortBy=999");
        using var stringResponse = await host.Client.GetAsync("/api/tickets?sortBy=NotValid");

        // Assert
        numericResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        stringResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ListTickets_PageSize101_ReturnsBadRequest()
    {
        // Arrange
        await using var host = await CreateAuthenticatedAdminHostAsync();

        // Act
        using var response = await host.Client.GetAsync("/api/tickets?pageSize=101");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private static async Task<IdentityApiTestHost> CreateAuthenticatedAdminHostAsync()
    {
        var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        const string adminEmail = "sort-admin@example.com";
        var adminPassword = IdentityApiTestHost.NewPassword();
        await host.CreateIdentityUserAsync(adminEmail, adminPassword, "Sort Admin", Roles.Admin);
        await host.AuthenticateAsync(adminEmail, adminPassword);
        return host;
    }

    private static async Task<Guid> SeedLabsAndMachineAsync(IdentityApiTestHost host, params string[] labNames)
    {
        using var scope = host.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Lab? firstLab = null;
        foreach (var name in labNames)
        {
            var lab = Lab.Create(name, "Floor 1");
            firstLab ??= lab;
            dbContext.Labs.Add(lab);
        }

        var machine = Machine.Create("PC-SORT-01", firstLab!.Id);
        dbContext.Machines.Add(machine);
        await dbContext.SaveChangesAsync();
        return machine.Id;
    }

    private static async Task SeedTicketAsync(
        IdentityApiTestHost host,
        Guid machineId,
        IssueCategory category,
        Priority priority,
        string title,
        DateTime nowUtc)
    {
        using var scope = host.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ticket = Ticket.Create(
            machineId,
            Guid.NewGuid(),
            category,
            priority,
            title,
            "Ticket created for sorting test",
            nowUtc,
            nowUtc.AddHours(24));
        dbContext.Tickets.Add(ticket);
        await dbContext.SaveChangesAsync();
    }
}
