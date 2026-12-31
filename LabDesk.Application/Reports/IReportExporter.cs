namespace LabDesk.Application.Reports;

public interface IReportExporter
{
    string Format { get; }
    string ContentType { get; }
    string Export(object report);
}
