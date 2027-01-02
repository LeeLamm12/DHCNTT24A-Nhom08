using System.Net;
using System.Net.Http.Json;
using System.Text;
using FluentAssertions;
using LabDesk.API.Security;
using LabDesk.Application.Common;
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
        summaryResponse.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        summaryResponse.Content.Headers.ContentDisposition.FileName.Should().Be("ticket-summary.json");
        summaryResponse.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        var summary = await summaryResponse.Content.ReadFromJsonAsync<TicketSummaryReportDto>();
        summary!.TotalTickets.Should().Be(2);
        summary.Statuses.Should().ContainSingle(status => status.Status == "New" && status.TicketCount == 2);

        machineResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        machineResponse.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        machineResponse.Content.Headers.ContentDisposition.FileName.Should().Be("top-machines.json");
        machineResponse.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        var machines = await machineResponse.Content.ReadFromJsonAsync<List<TopMachineReportDto>>();
        machines.Should().ContainSingle().Which.Should().BeEquivalentTo(machine);
        query.LastMachineLimit.Should().Be(1);

        overdueResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        overdueResponse.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        overdueResponse.Content.Headers.ContentDisposition.FileName.Should().Be("overdue-tickets.json");
        overdueResponse.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        var overdueTickets = await overdueResponse.Content.ReadFromJsonAsync<PagedResult<OverdueTicketReportDto>>();
        overdueTickets!.Page.Should().Be(1);
        overdueTickets.PageSize.Should().Be(PageRequest.DefaultPageSize);
        overdueTickets.TotalCount.Should().Be(1);
        overdueTickets.TotalPages.Should().Be(1);
        overdueTickets.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(overdue);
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
        var overdueTickets = await overdueResponse.Content.ReadFromJsonAsync<PagedResult<OverdueTicketReportDto>>();
        overdueTickets!.Items.Should().BeEmpty();
        overdueTickets.Page.Should().Be(1);
        overdueTickets.PageSize.Should().Be(PageRequest.DefaultPageSize);
        overdueTickets.TotalCount.Should().Be(0);
        overdueTickets.TotalPages.Should().Be(0);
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

    [Fact]
    public async Task ExportJson_IsCaseInsensitiveAndReturnsJsonUtf8()
    {
        var query = new StubTicketReportQuery(
            new TicketSummaryReportDto([new TicketStatusCountDto("New", 3)], 3, 2.25m), [], []);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Admin);

        using var response = await client.GetAsync("/api/reports/ticket-summary?format=JSON");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        response.Content.Headers.ContentDisposition.FileName.Should().Be("ticket-summary.json");
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        response.Content.Headers.ContentType.CharSet.Should().Be("utf-8");
        var jsonBytes = await response.Content.ReadAsByteArrayAsync();
        jsonBytes.Take(Encoding.UTF8.GetPreamble().Length)
            .SequenceEqual(Encoding.UTF8.GetPreamble()).Should().BeFalse();
        var report = await response.Content.ReadFromJsonAsync<TicketSummaryReportDto>();
        report!.TotalTickets.Should().Be(3);
        report.AverageResolutionHours.Should().Be(2.25m);
    }

    [Fact]
    public async Task ExportCsv_EscapesCommaQuotesAndNewlinesAsUtf8()
    {
        var machine = new TopMachineReportDto(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            "PC,01",
            "Phòng, \"A\"",
            "Floor\r\n2",
            4);
        var query = new StubTicketReportQuery(EmptySummary(), [machine], []);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Admin);

        using var response = await client.GetAsync("/api/reports/top-machines?format=csv");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        response.Content.Headers.ContentType.CharSet.Should().Be("utf-8");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var preamble = Encoding.UTF8.GetPreamble();
        bytes.Take(preamble.Length).SequenceEqual(preamble).Should().BeTrue();
        var csv = Encoding.UTF8.GetString(bytes, preamble.Length, bytes.Length - preamble.Length);
        csv.Should().Be(
            "MachineId,MachineCode,LabName,LabLocation,TicketCount\r\n" +
            "11111111-1111-1111-1111-111111111111,\"PC,01\",\"Phòng, \"\"A\"\"\",\"Floor\r\n2\",4\r\n");
    }

    [Theory]
    [InlineData("=SUM(1+1)")]
    [InlineData("+cmd")]
    [InlineData("-cmd")]
    [InlineData("@SUM(1+1)")]
    [InlineData("\tformula")]
    [InlineData("\rformula")]
    public async Task ExportCsv_PrefixesFormulaCharactersInTicketTitle(string title)
    {
        var ticket = new OverdueTicketReportDto(
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            "LD-02",
            title,
            "Overdue",
            DateTime.UnixEpoch,
            DateTime.UnixEpoch,
            "PC-02",
            "Lab B",
            "Floor 2");
        var query = new StubTicketReportQuery(EmptySummary(), [], [ticket]);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Admin);

        using var response = await client.GetAsync("/api/reports/overdue-tickets?format=csv");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var preamble = Encoding.UTF8.GetPreamble();
        bytes.Take(preamble.Length).SequenceEqual(preamble).Should().BeTrue();
        var csv = Encoding.UTF8.GetString(bytes, preamble.Length, bytes.Length - preamble.Length);
        var expectedTitle = $"'{title}";
        if (expectedTitle.IndexOfAny([',', '"', '\r', '\n']) >= 0)
        {
            expectedTitle = $"\"{expectedTitle.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        csv.Should().Contain(expectedTitle);
    }

    [Fact]
    public async Task ExportCsv_SupportsAllThreeReports()
    {
        var query = new StubTicketReportQuery(
            new TicketSummaryReportDto([new TicketStatusCountDto("New", 1)], 1, null),
            [new TopMachineReportDto(Guid.NewGuid(), "PC-01", "Lab A", "Floor 1", 1)],
            [new OverdueTicketReportDto(
                Guid.NewGuid(), "LD-01", "Issue", "InProgress", DateTime.UtcNow, DateTime.UtcNow,
                "PC-01", "Lab A", "Floor 1")]);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Admin);

        var paths = new[]
        {
            "/api/reports/ticket-summary?format=csv",
            "/api/reports/top-machines?format=csv",
            "/api/reports/overdue-tickets?format=csv"
        };
        var responses = new List<HttpResponseMessage>();
        try
        {
            foreach (var path in paths)
            {
                responses.Add(await client.GetAsync(path));
            }

            responses.Should().OnlyContain(response => response.StatusCode == HttpStatusCode.OK);
            responses[0].Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
            responses[0].Content.Headers.ContentDisposition!.FileName.Should().Be("ticket-summary.csv");
            responses[1].Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
            responses[1].Content.Headers.ContentDisposition!.FileName.Should().Be("top-machines.csv");
            responses[2].Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
            responses[2].Content.Headers.ContentDisposition!.FileName.Should().Be("overdue-tickets.csv");
            responses.Should().OnlyContain(response =>
                response.Content.Headers.ContentType != null &&
                response.Content.Headers.ContentType.MediaType == "text/csv" &&
                response.Content.Headers.ContentType.CharSet == "utf-8");
            (await responses[0].Content.ReadAsStringAsync()).Should().Contain("AverageResolutionHours");
            (await responses[1].Content.ReadAsStringAsync()).Should().Contain("MachineCode");
            (await responses[2].Content.ReadAsStringAsync()).Should().Contain("TicketCode");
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
    public async Task UnsupportedExportFormat_ReturnsBadRequestWithoutQuerying()
    {
        var query = new StubTicketReportQuery(EmptySummary(), [], []);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Admin);

        using var response = await client.GetAsync("/api/reports/ticket-summary?format=xml");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        query.SummaryCallCount.Should().Be(0);
    }

    [Fact]
    public async Task OverdueTickets_ReturnsRequestedPageAndTotalCount()
    {
        var overdue = Enumerable.Range(1, 5)
            .Select(index => new OverdueTicketReportDto(
                Guid.NewGuid(), $"LD-{index:00}", $"Issue {index}", TicketStatus.InProgress.ToString(),
                new DateTime(2026, 5, index, 10, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 5, index, 10, 5, 0, DateTimeKind.Utc),
                $"PC-{index:00}", "Lab A", "Floor 1"))
            .ToArray();
        var query = new StubTicketReportQuery(EmptySummary(), [], overdue);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Admin);

        using var response = await client.GetAsync("/api/reports/overdue-tickets?page=2&pageSize=2");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<PagedResult<OverdueTicketReportDto>>();
        result!.Page.Should().Be(2);
        result.PageSize.Should().Be(2);
        result.TotalCount.Should().Be(5);
        result.TotalPages.Should().Be(3);
        result.Items.Select(item => item.TicketCode).Should().Equal("LD-03", "LD-04");
        query.LastOverduePageRequest!.Page.Should().Be(2);
        query.LastOverduePageRequest.PageSize.Should().Be(2);
    }

    [Fact]
    public async Task OverdueTickets_PageSizeTooLarge_ReturnsBadRequestWithoutQuerying()
    {
        var query = new StubTicketReportQuery(EmptySummary(), [], []);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Admin);

        using var response = await client.GetAsync("/api/reports/overdue-tickets?pageSize=101");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        query.OverdueCallCount.Should().Be(0);
    }

    [Fact]
    public async Task OverdueTickets_ExportCsv_ReturnsAllRowsWithoutTruncation()
    {
        var overdue = Enumerable.Range(1, 25)
            .Select(index => new OverdueTicketReportDto(
                Guid.NewGuid(), $"LD-{index:00}", $"Issue {index}", TicketStatus.InProgress.ToString(),
                new DateTime(2026, 5, 1, 10, index, 0, DateTimeKind.Utc),
                new DateTime(2026, 5, 1, 10, index + 1, 0, DateTimeKind.Utc),
                $"PC-{index:00}", "Lab A", "Floor 1"))
            .ToArray();
        var query = new StubTicketReportQuery(EmptySummary(), [], overdue);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Admin);

        using var response = await client.GetAsync("/api/reports/overdue-tickets?format=csv&page=2&pageSize=2");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var preamble = Encoding.UTF8.GetPreamble();
        bytes.Take(preamble.Length).SequenceEqual(preamble).Should().BeTrue();
        var csv = Encoding.UTF8.GetString(bytes, preamble.Length, bytes.Length - preamble.Length);
        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        lines.Should().HaveCount(26);
        foreach (var ticket in overdue)
        {
            csv.Should().Contain(ticket.TicketCode);
        }

        query.LastOverduePageRequest.Should().BeNull();
    }

    [Fact]
    public async Task Student_CannotExportReport()
    {
        var query = new StubTicketReportQuery(EmptySummary(), [], []);
        using var factory = CreateFactory(query);
        using var client = factory.CreateClient();
        AuthenticateAs(client, Roles.Student);

        using var response = await client.GetAsync("/api/reports/overdue-tickets?format=csv");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        query.OverdueCallCount.Should().Be(0);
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
        public PageRequest? LastOverduePageRequest { get; private set; }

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

        public Task<PagedResult<OverdueTicketReportDto>> GetOverdueTicketsAsync(
            PageRequest pageRequest,
            CancellationToken cancellationToken = default)
        {
            OverdueCallCount++;
            LastOverduePageRequest = pageRequest;
            var items = overdue.Skip(pageRequest.Skip).Take(pageRequest.PageSize).ToArray();
            return Task.FromResult(new PagedResult<OverdueTicketReportDto>(
                items,
                pageRequest.Page,
                pageRequest.PageSize,
                overdue.Count));
        }
    }
}
