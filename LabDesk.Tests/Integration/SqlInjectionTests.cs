using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.API.Contracts;
using LabDesk.Application.Tickets;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Infrastructure.Persistence;
using LabDesk.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LabDesk.Tests.Integration;

public sealed class SqlInjectionTests
{
    private const string Payload = "' OR 1=1 --";

    [Fact]
    public async Task Login_InjectionInPassword_ReturnsUnauthorized()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        const string email = "sqli-login@example.com";
        await host.CreateIdentityUserAsync(email, IdentityApiTestHost.NewPassword(), "Sqli Login", Roles.Student);

        using var response = await host.LoginAsync(email, Payload);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreateTicket_InjectionInTitle_IsStoredAsPlainText()
    {
        await using var host = await CreateHostAsync("sqli-student@example.com", Roles.Student);
        var machineId = await SeedMachineAsync(host);

        using var created = await host.Client.PostAsJsonAsync("/api/tickets", new CreateTicketRequest
        {
            MachineId = machineId,
            Category = IssueCategory.Hardware,
            Priority = Priority.Normal,
            Title = Payload,
            Description = "'; DROP TABLE tickets; --"
        });

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var ticket = await created.Content.ReadFromJsonAsync<TicketDto>();
        ticket!.Title.Should().Be(Payload);
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Tickets.CountAsync()).Should().Be(1);
    }

    [Theory]
    [InlineData("/api/reports/top-machines?limit=1%20OR%201%3D1")]
    public async Task Reports_InjectionInQueryString_ReturnsBadRequest(string url)
    {
        await using var host = await CreateHostAsync("sqli-admin@example.com", Roles.Admin);

        using var response = await host.Client.GetAsync(url);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private static async Task<IdentityApiTestHost> CreateHostAsync(string email, string role)
    {
        var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var password = IdentityApiTestHost.NewPassword();
        await host.CreateIdentityUserAsync(email, password, "Sqli User", role);
        await host.AuthenticateAsync(email, password);
        return host;
    }

    private static async Task<Guid> SeedMachineAsync(IdentityApiTestHost host)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var lab = Lab.Create("Sqli lab", "Floor 1");
        var machine = Machine.Create("PC-SQLI-1", lab.Id);
        db.AddRange(lab, machine);
        await db.SaveChangesAsync();
        return machine.Id;
    }
}
