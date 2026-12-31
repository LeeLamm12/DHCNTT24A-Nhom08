using System.Text.Json;

namespace LabDesk.Application.Reports;

public sealed class JsonReportExporter : IReportExporter
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public string Format => "json";
    public string ContentType => "application/json; charset=utf-8";

    public string Export(object report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return JsonSerializer.Serialize(report, report.GetType(), Options);
    }
}
