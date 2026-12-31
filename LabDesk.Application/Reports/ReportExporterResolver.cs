namespace LabDesk.Application.Reports;

public sealed class ReportExporterResolver
{
    private readonly IReadOnlyDictionary<string, IReportExporter> _exporters;

    public ReportExporterResolver(IEnumerable<IReportExporter> exporters)
    {
        _exporters = exporters.ToDictionary(exporter => exporter.Format, StringComparer.OrdinalIgnoreCase);
    }

    public bool TryResolve(string? format, out IReportExporter? exporter)
    {
        var requestedFormat = format ?? "json";
        return _exporters.TryGetValue(requestedFormat, out exporter);
    }
}
