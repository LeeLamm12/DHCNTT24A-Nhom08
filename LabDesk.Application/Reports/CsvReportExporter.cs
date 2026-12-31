using System.Globalization;
using System.Text;

namespace LabDesk.Application.Reports;

public sealed class CsvReportExporter : IReportExporter
{
    private const string NewLine = "\r\n";

    public string Format => "csv";
    public string ContentType => "text/csv; charset=utf-8";

    public string Export(object report)
    {
        ArgumentNullException.ThrowIfNull(report);

        return report switch
        {
            TicketSummaryReportDto summary => ExportSummary(summary),
            IEnumerable<TopMachineReportDto> machines => WriteRows(
                ["MachineId", "MachineCode", "LabName", "LabLocation", "TicketCount"],
                machines.Select(machine => new string?[]
                {
                    machine.MachineId.ToString("D"),
                    machine.MachineCode,
                    machine.LabName,
                    machine.LabLocation,
                    machine.TicketCount.ToString(CultureInfo.InvariantCulture)
                })),
            IEnumerable<OverdueTicketReportDto> tickets => WriteRows(
                ["TicketId", "TicketCode", "Title", "Status", "DueAtUtc", "OverdueAtUtc", "MachineCode", "LabName", "LabLocation"],
                tickets.Select(ticket => new string?[]
                {
                    ticket.TicketId.ToString("D"),
                    ticket.TicketCode,
                    ticket.Title,
                    ticket.Status,
                    ticket.DueAtUtc.ToString("O", CultureInfo.InvariantCulture),
                    ticket.OverdueAtUtc?.ToString("O", CultureInfo.InvariantCulture),
                    ticket.MachineCode,
                    ticket.LabName,
                    ticket.LabLocation
                })),
            _ => throw new ArgumentException(
                $"Report type '{report.GetType().Name}' is not supported by the CSV exporter.",
                nameof(report))
        };
    }

    private static string ExportSummary(TicketSummaryReportDto report)
    {
        var rows = report.Statuses.Select(status => new string?[]
        {
            status.Status,
            status.TicketCount.ToString(CultureInfo.InvariantCulture),
            report.TotalTickets.ToString(CultureInfo.InvariantCulture),
            report.AverageResolutionHours?.ToString(CultureInfo.InvariantCulture)
        }).ToList();

        if (rows.Count == 0)
        {
            rows.Add(
            [
                null,
                null,
                report.TotalTickets.ToString(CultureInfo.InvariantCulture),
                report.AverageResolutionHours?.ToString(CultureInfo.InvariantCulture)
            ]);
        }

        return WriteRows(
            ["Status", "TicketCount", "TotalTickets", "AverageResolutionHours"],
            rows);
    }

    private static string WriteRows(IReadOnlyList<string> headers, IEnumerable<string?[]> rows)
    {
        var builder = new StringBuilder();
        AppendRow(builder, headers);
        foreach (var row in rows)
        {
            AppendRow(builder, row);
        }

        return builder.ToString();
    }

    private static void AppendRow(StringBuilder builder, IEnumerable<string?> fields)
    {
        var first = true;
        foreach (var field in fields)
        {
            if (!first)
            {
                builder.Append(',');
            }

            builder.Append(Escape(field));
            first = false;
        }

        builder.Append(NewLine);
    }

    private static string Escape(string? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        if (value.Length > 0 && value[0] is ('=' or '+' or '-' or '@' or '\t' or '\r'))
        {
            value = $"'{value}";
        }

        if (value.IndexOfAny([',', '"', '\r', '\n']) < 0)
        {
            return value;
        }

        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
