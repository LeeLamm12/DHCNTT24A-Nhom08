using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using LabDesk.Application.Common;
using LabDesk.Domain.Enums;
using LabDesk.Infrastructure.Reports;

namespace LabDesk.Tests.Infrastructure;

public sealed class DapperTicketReportQueryTests
{
    [Fact]
    public async Task GetTicketSummaryAsync_ReturnsCountsAndAverageResolutionTime()
    {
        var connection = CreateConnection((_, _) => CreateTable(
            ("Status", typeof(string)),
            ("TicketCount", typeof(long)),
            ("AverageResolutionHours", typeof(decimal)),
            ["New", 2L, 6.5m],
            ["Assigned", 1L, 6.5m],
            ["InProgress", 0L, 6.5m],
            ["Resolved", 3L, 6.5m],
            ["Closed", 0L, 6.5m],
            ["Rejected", 1L, 6.5m],
            ["Cancelled", 0L, 6.5m]));
        var query = CreateQuery(connection);

        var report = await query.GetTicketSummaryAsync();

        report.TotalTickets.Should().Be(7);
        report.AverageResolutionHours.Should().Be(6.5m);
        report.Statuses.Should().ContainSingle(status => status.Status == TicketStatus.Resolved.ToString())
            .Which.TicketCount.Should().Be(3);
        connection.LastCommandText.Should().Contain("FROM tickets");
        connection.LastParameters.Cast<DbParameter>().Should().Contain(parameter =>
            parameter.ParameterName == "ResolvedStatus" && Equals(parameter.Value, TicketStatus.Resolved.ToString()));
    }

    [Fact]
    public async Task GetTicketSummaryAsync_WhenThereAreNoTickets_ReturnsZeroCountsAndNullAverage()
    {
        var connection = CreateConnection((_, _) => CreateTable(
            ("Status", typeof(string)),
            ("TicketCount", typeof(long)),
            ("AverageResolutionHours", typeof(decimal)),
            ["New", 0L, DBNull.Value],
            ["Assigned", 0L, DBNull.Value],
            ["InProgress", 0L, DBNull.Value],
            ["Resolved", 0L, DBNull.Value],
            ["Closed", 0L, DBNull.Value],
            ["Rejected", 0L, DBNull.Value],
            ["Cancelled", 0L, DBNull.Value]));
        var query = CreateQuery(connection);

        var report = await query.GetTicketSummaryAsync();

        report.TotalTickets.Should().Be(0);
        report.Statuses.Should().HaveCount(7).And.OnlyContain(status => status.TicketCount == 0);
        report.AverageResolutionHours.Should().BeNull();
    }

    [Fact]
    public async Task GetTopMachinesByTicketCountAsync_UsesLimitParameterAndReturnsMachineAndLab()
    {
        var connection = CreateConnection((_, parameters) =>
        {
            parameters.Cast<DbParameter>().Single(parameter => parameter.ParameterName == "Limit")
                .Value.Should().Be(2);
            return CreateTable(
                ("MachineId", typeof(Guid)),
                ("MachineCode", typeof(string)),
                ("LabName", typeof(string)),
                ("LabLocation", typeof(string)),
                ("TicketCount", typeof(long)),
                [Guid.NewGuid(), "PC-01", "Lab A", "Floor 1", 12L],
                [Guid.NewGuid(), "PC-02", "Lab B", "Floor 2", 8L]);
        });
        var query = CreateQuery(connection);

        var report = await query.GetTopMachinesByTicketCountAsync(2);

        report.Should().HaveCount(2);
        report[0].MachineCode.Should().Be("PC-01");
        report[0].LabName.Should().Be("Lab A");
        report[0].TicketCount.Should().Be(12);
        connection.LastCommandText.Should().Contain("LIMIT @Limit");
    }

    [Fact]
    public async Task GetTopMachinesByTicketCountAsync_RejectsLimitOutsideAllowedRange()
    {
        var query = CreateQuery(CreateConnection((_, _) => throw new InvalidOperationException("Query should not execute.")));

        var act = () => query.GetTopMachinesByTicketCountAsync(0);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task GetOverdueTicketsAsync_ReturnsOnlyReportFieldsAndUsesOpenStatuses()
    {
        var ticketId = Guid.NewGuid();
        var dueAtUtc = new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc);
        var overdueAtUtc = dueAtUtc.AddMinutes(1);
        var connection = CreateConnection((_, parameters) =>
        {
            parameters.Cast<DbParameter>().Select(parameter => parameter.Value).Should()
                .Contain([TicketStatus.New.ToString(), TicketStatus.Assigned.ToString(), TicketStatus.InProgress.ToString()]);
            return CreateTable(
                ("TicketId", typeof(Guid)),
                ("TicketCode", typeof(string)),
                ("Title", typeof(string)),
                ("Status", typeof(string)),
                ("DueAtUtc", typeof(DateTime)),
                ("OverdueAtUtc", typeof(DateTime)),
                ("MachineCode", typeof(string)),
                ("LabName", typeof(string)),
                ("LabLocation", typeof(string)),
                [ticketId, "LD-20260501-ABC123", "Machine failure", "InProgress", dueAtUtc,
                    overdueAtUtc, "PC-07", "Lab A", "Floor 1"]);
        });
        var query = CreateQuery(connection);

        var report = await query.GetOverdueTicketsAsync();

        report.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            TicketId = ticketId,
            TicketCode = "LD-20260501-ABC123",
            Title = "Machine failure",
            Status = "InProgress",
            DueAtUtc = dueAtUtc,
            OverdueAtUtc = overdueAtUtc,
            MachineCode = "PC-07",
            LabName = "Lab A",
            LabLocation = "Floor 1"
        });
        connection.LastCommandText.Should().Contain("ticket.\"IsOverdue\" = TRUE");
        connection.LastCommandText.Should().Contain("ticket.\"Status\" IN (@NewStatus, @AssignedStatus, @InProgressStatus)");
        connection.LastCommandText.Should().Contain("ORDER BY ticket.\"DueAtUtc\" ASC, ticket.\"Code\" ASC, ticket.\"Id\" ASC");
    }

    [Fact]
    public async Task GetOverdueTicketsAsync_WithPageRequest_UsesCountAndParameterizedPagingInSql()
    {
        var ticketId = Guid.NewGuid();
        var dueAtUtc = new DateTime(2026, 5, 2, 10, 0, 0, DateTimeKind.Utc);
        var overdueAtUtc = dueAtUtc.AddMinutes(5);
        var executedCommands = new List<string>();
        var connection = new StubDbConnection(
            (sql, parameters) =>
            {
                executedCommands.Add(sql);
                parameters.Cast<DbParameter>().Select(parameter => parameter.Value).Should()
                    .Contain([TicketStatus.New.ToString(), TicketStatus.Assigned.ToString(), TicketStatus.InProgress.ToString()]);
                parameters.Cast<DbParameter>().Single(parameter => parameter.ParameterName == "Limit")
                    .Value.Should().Be(2);
                parameters.Cast<DbParameter>().Single(parameter => parameter.ParameterName == "Offset")
                    .Value.Should().Be(2);
                return CreateTable(
                    ("TicketId", typeof(Guid)),
                    ("TicketCode", typeof(string)),
                    ("Title", typeof(string)),
                    ("Status", typeof(string)),
                    ("DueAtUtc", typeof(DateTime)),
                    ("OverdueAtUtc", typeof(DateTime)),
                    ("MachineCode", typeof(string)),
                    ("LabName", typeof(string)),
                    ("LabLocation", typeof(string)),
                    [ticketId, "LD-03", "Keyboard failure", "Assigned", dueAtUtc,
                        overdueAtUtc, "PC-03", "Lab B", "Floor 2"]);
            },
            (sql, parameters) =>
            {
                executedCommands.Add(sql);
                parameters.Cast<DbParameter>().Select(parameter => parameter.Value).Should()
                    .Contain([TicketStatus.New.ToString(), TicketStatus.Assigned.ToString(), TicketStatus.InProgress.ToString()]);
                return 5L;
            });
        var query = CreateQuery(connection);

        var result = await query.GetOverdueTicketsAsync(new PageRequest(page: 2, pageSize: 2));

        result.Page.Should().Be(2);
        result.PageSize.Should().Be(2);
        result.TotalCount.Should().Be(5);
        result.TotalPages.Should().Be(3);
        result.Items.Should().ContainSingle().Which.TicketCode.Should().Be("LD-03");
        executedCommands.Should().HaveCount(2);
        executedCommands[0].Should().Contain("SELECT COUNT(*)");
        executedCommands[0].Should().Contain("ticket.\"IsOverdue\" = TRUE");
        executedCommands[1].Should().Contain("ORDER BY ticket.\"DueAtUtc\" ASC, ticket.\"Code\" ASC, ticket.\"Id\" ASC");
        executedCommands[1].Should().Contain("LIMIT @Limit OFFSET @Offset");
    }

    private static DapperTicketReportQuery CreateQuery(StubDbConnection connection) =>
        new(_ => ValueTask.FromResult<DbConnection>(connection));

    private static StubDbConnection CreateConnection(Func<string, DbParameterCollection, DbDataReader> execute) =>
        new(execute);

    private static DataTableReader CreateTable(
        (string Name, Type Type) first,
        (string Name, Type Type) second,
        (string Name, Type Type) third,
        params object?[][] rows) => CreateTable([first, second, third], rows);

    private static DataTableReader CreateTable(
        (string Name, Type Type) first,
        (string Name, Type Type) second,
        (string Name, Type Type) third,
        (string Name, Type Type) fourth,
        (string Name, Type Type) fifth,
        params object?[][] rows) => CreateTable([first, second, third, fourth, fifth], rows);

    private static DataTableReader CreateTable(
        (string Name, Type Type) first,
        (string Name, Type Type) second,
        (string Name, Type Type) third,
        (string Name, Type Type) fourth,
        (string Name, Type Type) fifth,
        (string Name, Type Type) sixth,
        (string Name, Type Type) seventh,
        (string Name, Type Type) eighth,
        (string Name, Type Type) ninth,
        params object?[][] rows) => CreateTable(
            [first, second, third, fourth, fifth, sixth, seventh, eighth, ninth], rows);

    private static DataTableReader CreateTable(
        IReadOnlyList<(string Name, Type Type)> columns,
        IReadOnlyList<object?[]> rows)
    {
        var table = new DataTable();
        foreach (var column in columns)
        {
            table.Columns.Add(column.Name, column.Type);
        }

        foreach (var row in rows)
        {
            table.Rows.Add(row.Select(value => value ?? DBNull.Value).ToArray());
        }

        return table.CreateDataReader();
    }

    private sealed class StubDbConnection(
        Func<string, DbParameterCollection, DbDataReader> execute,
        Func<string, DbParameterCollection, object?>? executeScalar = null) : DbConnection
    {
        private ConnectionState _state = ConnectionState.Closed;

        public string LastCommandText { get; private set; } = string.Empty;
        public DbParameterCollection LastParameters { get; private set; } = new StubDbParameterCollection();
        [AllowNull]
        public override string ConnectionString { get; set; } = string.Empty;
        public override string Database => "ReportsTest";
        public override string DataSource => "ReportsTest";
        public override string ServerVersion => "1.0";
        public override ConnectionState State => _state;

        public override void ChangeDatabase(string databaseName) { }
        public override void Close() => _state = ConnectionState.Closed;
        public override void Open() => _state = ConnectionState.Open;
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
            throw new NotSupportedException();
        protected override DbCommand CreateDbCommand() => new StubDbCommand(this);

        internal DbDataReader Execute(string commandText, DbParameterCollection parameters)
        {
            LastCommandText = commandText;
            LastParameters = parameters;
            return execute(commandText, parameters);
        }

        internal object? ExecuteScalar(string commandText, DbParameterCollection parameters)
        {
            LastCommandText = commandText;
            LastParameters = parameters;
            return (executeScalar ?? throw new NotSupportedException())(commandText, parameters);
        }
    }

    private sealed class StubDbCommand(StubDbConnection connection) : DbCommand
    {
        private readonly StubDbParameterCollection _parameters = new();

        [AllowNull]
        public override string CommandText { get; set; } = string.Empty;
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; } = CommandType.Text;
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; } = connection;
        protected override DbParameterCollection DbParameterCollection => _parameters;
        protected override DbTransaction? DbTransaction { get; set; }

        public override void Cancel() { }
        public override int ExecuteNonQuery() => throw new NotSupportedException();
        public override object? ExecuteScalar() => connection.ExecuteScalar(CommandText, _parameters);
        public override void Prepare() { }
        protected override DbParameter CreateDbParameter() => new StubDbParameter();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) =>
            connection.Execute(CommandText, _parameters);
    }

    private sealed class StubDbParameter : DbParameter
    {
        public override DbType DbType { get; set; }
        public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
        public override bool IsNullable { get; set; }
        [AllowNull]
        public override string ParameterName { get; set; } = string.Empty;
        [AllowNull]
        public override string SourceColumn { get; set; } = string.Empty;
        public override object? Value { get; set; }
        public override bool SourceColumnNullMapping { get; set; }
        public override int Size { get; set; }
        public override void ResetDbType() => DbType = DbType.Object;
    }

    private sealed class StubDbParameterCollection : DbParameterCollection
    {
        private readonly List<DbParameter> _items = [];
        public override int Count => _items.Count;
        public override object SyncRoot => ((System.Collections.ICollection)_items).SyncRoot;
        public override int Add(object value) { _items.Add((DbParameter)value); return _items.Count - 1; }
        public override void AddRange(Array values) { foreach (var value in values) Add(value!); }
        public override void Clear() => _items.Clear();
        public override bool Contains(object value) => _items.Contains((DbParameter)value);
        public override bool Contains(string value) => IndexOf(value) >= 0;
        public override void CopyTo(Array array, int index) => ((System.Collections.ICollection)_items).CopyTo(array, index);
        public override System.Collections.IEnumerator GetEnumerator() => _items.GetEnumerator();
        public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);
        public override int IndexOf(string parameterName) => _items.FindIndex(parameter => parameter.ParameterName == parameterName);
        public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);
        public override void Remove(object value) => _items.Remove((DbParameter)value);
        public override void RemoveAt(int index) => _items.RemoveAt(index);
        public override void RemoveAt(string parameterName) => _items.RemoveAt(IndexOf(parameterName));
        protected override DbParameter GetParameter(int index) => _items[index];
        protected override DbParameter GetParameter(string parameterName) => _items[IndexOf(parameterName)];
        protected override void SetParameter(int index, DbParameter value) => _items[index] = value;
        protected override void SetParameter(string parameterName, DbParameter value)
        {
            var index = IndexOf(parameterName);
            if (index < 0) _items.Add(value); else _items[index] = value;
        }
    }
}
