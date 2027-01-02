using System.Data.Common;
using Dapper;
using LabDesk.Application.Common;
using LabDesk.Application.Reports;
using LabDesk.Domain.Enums;

namespace LabDesk.Infrastructure.Reports;

public sealed class DapperTicketReportQuery(
    Func<CancellationToken, ValueTask<DbConnection>> openConnection) : ITicketReportQuery
{
    private const string TicketSummarySql = """
        WITH status_options("Status", "SortOrder") AS (
            VALUES
                (@NewStatus, 0),
                (@AssignedStatus, 1),
                (@InProgressStatus, 2),
                (@ResolvedStatus, 3),
                (@ClosedStatus, 4),
                (@RejectedStatus, 5),
                (@CancelledStatus, 6)
        ), average_resolution AS (
            SELECT AVG(EXTRACT(EPOCH FROM (ticket."ResolvedAtUtc" - ticket."CreatedAtUtc")) / 3600.0)
                AS "AverageResolutionHours"
            FROM tickets AS ticket
            WHERE ticket."ResolvedAtUtc" IS NOT NULL
        )
        SELECT status_option."Status" AS "Status",
               COUNT(ticket."Id") AS "TicketCount",
               average_resolution."AverageResolutionHours" AS "AverageResolutionHours"
        FROM status_options AS status_option
        CROSS JOIN average_resolution
        LEFT JOIN tickets AS ticket ON ticket."Status" = status_option."Status"
        GROUP BY status_option."Status", status_option."SortOrder", average_resolution."AverageResolutionHours"
        ORDER BY status_option."SortOrder";
        """;

    private const string TopMachinesSql = """
        SELECT machine."Id" AS "MachineId",
               machine."Code" AS "MachineCode",
               lab."Name" AS "LabName",
               lab."Location" AS "LabLocation",
               COUNT(ticket."Id") AS "TicketCount"
        FROM machines AS machine
        INNER JOIN labs AS lab ON lab."Id" = machine."LabId"
        INNER JOIN tickets AS ticket ON ticket."MachineId" = machine."Id"
        GROUP BY machine."Id", machine."Code", lab."Name", lab."Location"
        ORDER BY COUNT(ticket."Id") DESC, machine."Code" ASC
        LIMIT @Limit;
        """;

    private const string OverdueTicketsFromWhereSql = """
        FROM tickets AS ticket
        INNER JOIN machines AS machine ON machine."Id" = ticket."MachineId"
        INNER JOIN labs AS lab ON lab."Id" = machine."LabId"
        WHERE ticket."IsOverdue" = TRUE
          AND ticket."Status" IN (@NewStatus, @AssignedStatus, @InProgressStatus)
        """;

    private const string OverdueTicketsSelectSql = """
        SELECT ticket."Id" AS "TicketId",
               ticket."Code" AS "TicketCode",
               ticket."Title" AS "Title",
               ticket."Status" AS "Status",
               ticket."DueAtUtc" AS "DueAtUtc",
               ticket."OverdueAtUtc" AS "OverdueAtUtc",
               machine."Code" AS "MachineCode",
               lab."Name" AS "LabName",
               lab."Location" AS "LabLocation"
        """;

    private const string OverdueTicketsSql = $"""
        {OverdueTicketsSelectSql}
        {OverdueTicketsFromWhereSql}
        ORDER BY ticket."DueAtUtc" ASC, ticket."Code" ASC, ticket."Id" ASC;
        """;

    private const string OverdueTicketsCountSql = $"""
        SELECT COUNT(*)
        {OverdueTicketsFromWhereSql};
        """;

    private const string OverdueTicketsPagedSql = $"""
        {OverdueTicketsSelectSql}
        {OverdueTicketsFromWhereSql}
        ORDER BY ticket."DueAtUtc" ASC, ticket."Code" ASC, ticket."Id" ASC
        LIMIT @Limit OFFSET @Offset;
        """;

    public async Task<TicketSummaryReportDto> GetTicketSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = await openConnection(cancellationToken).ConfigureAwait(false);
        var rows = (await connection.QueryAsync<TicketStatusSummaryRow>(
                new CommandDefinition(TicketSummarySql, CreateStatusParameters(), cancellationToken: cancellationToken))
            .ConfigureAwait(false)).AsList();

        var statuses = rows
            .Select(row => new TicketStatusCountDto(row.Status, row.TicketCount))
            .ToArray();

        return new TicketSummaryReportDto(
            statuses,
            statuses.Sum(status => status.TicketCount),
            rows.FirstOrDefault()?.AverageResolutionHours);
    }

    public async Task<IReadOnlyList<TopMachineReportDto>> GetTopMachinesByTicketCountAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, 100);

        await using var connection = await openConnection(cancellationToken).ConfigureAwait(false);
        var rows = await connection.QueryAsync<TopMachineReportDto>(
                new CommandDefinition(TopMachinesSql, new { Limit = limit }, cancellationToken: cancellationToken))
            .ConfigureAwait(false);
        return rows.AsList();
    }

    public async Task<IReadOnlyList<OverdueTicketReportDto>> GetOverdueTicketsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = await openConnection(cancellationToken).ConfigureAwait(false);
        var rows = await connection.QueryAsync<OverdueTicketReportDto>(
                new CommandDefinition(OverdueTicketsSql, CreateOpenStatusParameters(), cancellationToken: cancellationToken))
            .ConfigureAwait(false);
        return rows.AsList();
    }

    public async Task<PagedResult<OverdueTicketReportDto>> GetOverdueTicketsAsync(
        PageRequest pageRequest,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pageRequest);

        await using var connection = await openConnection(cancellationToken).ConfigureAwait(false);
        var totalCount = await connection.ExecuteScalarAsync<long>(
                new CommandDefinition(
                    OverdueTicketsCountSql,
                    CreateOpenStatusParameters(),
                    cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        var items = totalCount == 0
            ? []
            : (await connection.QueryAsync<OverdueTicketReportDto>(
                    new CommandDefinition(
                        OverdueTicketsPagedSql,
                        CreateOverduePageParameters(pageRequest),
                        cancellationToken: cancellationToken))
                .ConfigureAwait(false)).AsList();

        return new PagedResult<OverdueTicketReportDto>(
            items,
            pageRequest.Page,
            pageRequest.PageSize,
            checked((int)totalCount));
    }

    private static object CreateStatusParameters() => new
    {
        NewStatus = TicketStatus.New.ToString(),
        AssignedStatus = TicketStatus.Assigned.ToString(),
        InProgressStatus = TicketStatus.InProgress.ToString(),
        ResolvedStatus = TicketStatus.Resolved.ToString(),
        ClosedStatus = TicketStatus.Closed.ToString(),
        RejectedStatus = TicketStatus.Rejected.ToString(),
        CancelledStatus = TicketStatus.Cancelled.ToString()
    };

    private static object CreateOpenStatusParameters() => new
    {
        NewStatus = TicketStatus.New.ToString(),
        AssignedStatus = TicketStatus.Assigned.ToString(),
        InProgressStatus = TicketStatus.InProgress.ToString()
    };

    private static object CreateOverduePageParameters(PageRequest pageRequest) => new
    {
        NewStatus = TicketStatus.New.ToString(),
        AssignedStatus = TicketStatus.Assigned.ToString(),
        InProgressStatus = TicketStatus.InProgress.ToString(),
        Limit = pageRequest.PageSize,
        Offset = pageRequest.Skip
    };

    private sealed class TicketStatusSummaryRow
    {
        public string Status { get; init; } = string.Empty;
        public long TicketCount { get; init; }
        public decimal? AverageResolutionHours { get; init; }
    }
}
