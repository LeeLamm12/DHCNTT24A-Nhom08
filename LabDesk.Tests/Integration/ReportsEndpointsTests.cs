using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.API.Security;
using LabDesk.Application.Reports;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Entities;
using LabDesk.Tests.Support;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LabDesk.Tests.Integration;

public sealed class ReportsEndpointsTests
{
    static ReportsEndpointsTests()
    {
        Environment.SetEnvironmentVariable(
            "JwtSettings__Secret", "test-only-jwt-secret-with-at-least-thirty-two-bytes");
    }

    [Fact]
    public async Task Admin_CanReadAllReportsAndReceivesReportData()
    {
        var machine = new TopMachineReportDto(Guid.NewGuid(), "PC-01", "Lab A", "Floor 1", 4);
        var overdue = new OverdueTicketReportDto(
            Guid.NewGuid(), "LD-20260501-ABC123", "Cannot boot", TicketStatus.InProgress.ToString(),
            new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 5, 1, 10, 5, 0, DateTimeKind.Utc), "PC-01", "Lab A", "Floor 1");
        var query = new StubTicketReportQuery(
            new TicketSummaryReportDto(
                [new TicketStatusCountDto(TicketStatus.New.ToString(), 2)], 2, null),
            [machine],
            [overdue]);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Admin);

        using var summaryResponse = await client.GetAsync("/api/reports/ticket-summary");
        using var machineResponse = await client.GetAsync("/api/reports/top-machines?limit=1");
        using var overdueResponse = await client.GetAsync("/api/reports/overdue-tickets");

        summaryResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var summary = await summaryResponse.Content.ReadFromJsonAsync<TicketSummaryReportDto>();
        summary!.TotalTickets.Should().Be(2);
        summary.Statuses.Should().ContainSingle(status => status.Status == "New" && status.TicketCount == 2);

        machineResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var machines = await machineResponse.Content.ReadFromJsonAsync<List<TopMachineReportDto>>();
        machines.Should().ContainSingle().Which.Should().BeEquivalentTo(machine);
        query.LastMachineLimit.Should().Be(1);

        overdueResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var overdueTickets = await overdueResponse.Content.ReadFromJsonAsync<List<OverdueTicketReportDto>>();
        overdueTickets.Should().ContainSingle().Which.Should().BeEquivalentTo(overdue);
    }

    [Fact]
    public async Task Student_IsForbiddenFromAllReports()
    {
        var query = new StubTicketReportQuery(EmptySummary(), [], []);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Student);

        var responses = new[]
        {
            await client.GetAsync("/api/reports/ticket-summary"),
            await client.GetAsync("/api/reports/top-machines"),
            await client.GetAsync("/api/reports/overdue-tickets")
        };
        try
        {
            responses.Should().OnlyContain(response => response.StatusCode == HttpStatusCode.Forbidden);
            query.SummaryCallCount.Should().Be(0);
            query.LastMachineLimit.Should().BeNull();
            query.OverdueCallCount.Should().Be(0);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task EmptyReports_ReturnZeroCountsNullAverageAndEmptyLists()
    {
        var query = new StubTicketReportQuery(EmptySummary(), [], []);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Admin);

        using var summaryResponse = await client.GetAsync("/api/reports/ticket-summary");
        using var machineResponse = await client.GetAsync("/api/reports/top-machines");
        using var overdueResponse = await client.GetAsync("/api/reports/overdue-tickets");

        var summary = await summaryResponse.Content.ReadFromJsonAsync<TicketSummaryReportDto>();
        summary!.TotalTickets.Should().Be(0);
        summary.AverageResolutionHours.Should().BeNull();
        summary.Statuses.Should().OnlyContain(status => status.TicketCount == 0);
        (await machineResponse.Content.ReadFromJsonAsync<List<TopMachineReportDto>>()).Should().BeEmpty();
        (await overdueResponse.Content.ReadFromJsonAsync<List<OverdueTicketReportDto>>()).Should().BeEmpty();
    }

    [Fact]
    public async Task TopMachines_PassesLimitAndReturnsRequestedNumberOfRows()
    {
        var machines = Enumerable.Range(1, 3)
            .Select(index => new TopMachineReportDto(Guid.NewGuid(), $"PC-{index:00}", "Lab A", "Floor 1", 4 - index))
            .ToArray();
        var query = new StubTicketReportQuery(EmptySummary(), machines, []);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Admin);

        using var response = await client.GetAsync("/api/reports/top-machines?limit=2");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<List<TopMachineReportDto>>()).Should().HaveCount(2);
        query.LastMachineLimit.Should().Be(2);
    }

    [Fact]
    public async Task TopMachines_InvalidLimit_ReturnsBadRequestWithoutQuerying()
    {
        var query = new StubTicketReportQuery(EmptySummary(), [], []);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Admin);

        using var response = await client.GetAsync("/api/reports/top-machines?limit=0");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        query.LastMachineLimit.Should().BeNull();
    }

    private static WebApplicationFactory<Program> CreateFactory(StubTicketReportQuery query) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Database:AutoSeed", "false");
            builder.UseDefaultServiceProvider(options =>
            {
                options.ValidateOnBuild = false;
                options.ValidateScopes = false;
            });
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ITicketReportQuery>();
                services.AddSingleton<ITicketReportQuery>(query);
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultScheme = TestAuthenticationHandler.SchemeName;
                }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                    TestAuthenticationHandler.SchemeName, _ => { });
            });
        });

    private static void AuthenticateAs(HttpClient client, string role) =>
        client.DefaultRequestHeaders.Add("X-Test-Role", role);

    private static TicketSummaryReportDto EmptySummary() => new(
        Enum.GetValues<TicketStatus>()
            .Select(status => new TicketStatusCountDto(status.ToString(), 0))
            .ToArray(),
        0,
        null);

    private sealed class StubTicketReportQuery(
        TicketSummaryReportDto summary,
        IReadOnlyList<TopMachineReportDto> machines,
        IReadOnlyList<OverdueTicketReportDto> overdue) : ITicketReportQuery
    {
        public int SummaryCallCount { get; private set; }
        public int OverdueCallCount { get; private set; }
        public int? LastMachineLimit { get; private set; }

        public Task<TicketSummaryReportDto> GetTicketSummaryAsync(CancellationToken cancellationToken = default)
        {
            SummaryCallCount++;
            return Task.FromResult(summary);
        }

        public Task<IReadOnlyList<TopMachineReportDto>> GetTopMachinesByTicketCountAsync(
            int limit,
            CancellationToken cancellationToken = default)
        {
            LastMachineLimit = limit;
            return Task.FromResult<IReadOnlyList<TopMachineReportDto>>(machines.Take(limit).ToArray());
        }

        public Task<IReadOnlyList<OverdueTicketReportDto>> GetOverdueTicketsAsync(
            CancellationToken cancellationToken = default)
        {
            OverdueCallCount++;
            return Task.FromResult(overdue);
        }
    }
}
