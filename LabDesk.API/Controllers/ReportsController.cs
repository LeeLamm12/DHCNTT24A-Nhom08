using System.ComponentModel.DataAnnotations;
using System.Text;
using LabDesk.API.Security;
using LabDesk.Application.Common;
using LabDesk.Application.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LabDesk.API.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class ReportsController(
    ITicketReportQuery reports,
    ReportExporterResolver exporterResolver) : ControllerBase
{
    [HttpGet("ticket-summary")]
    [ProducesResponseType(typeof(TicketSummaryReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> GetTicketSummary(
        [FromQuery] string? format,
        CancellationToken cancellationToken) =>
        ExportAsync("ticket-summary", format, reports.GetTicketSummaryAsync, cancellationToken);

    [HttpGet("top-machines")]
    [ProducesResponseType(typeof(IReadOnlyList<TopMachineReportDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> GetTopMachines(
        [FromQuery, Range(1, 100)] int limit = 10,
        [FromQuery] string? format = null,
        CancellationToken cancellationToken = default) =>
        ExportAsync("top-machines", format, token => reports.GetTopMachinesByTicketCountAsync(limit, token), cancellationToken);

    [HttpGet("overdue-tickets")]
    [ProducesResponseType(typeof(PagedResult<OverdueTicketReportDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOverdueTickets(
        [FromQuery] int page = PageRequest.DefaultPage,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        [FromQuery] string? format = null,
        CancellationToken cancellationToken = default)
    {
        if (!exporterResolver.TryResolve(format, out var exporter))
        {
            return UnsupportedFormatResult();
        }

        if (string.Equals(exporter!.Format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            return await ExportWithExporterAsync(
                "overdue-tickets",
                exporter,
                reports.GetOverdueTicketsAsync,
                cancellationToken).ConfigureAwait(false);
        }

        var pageRequest = new PageRequest(page, pageSize);
        return await ExportWithExporterAsync(
            "overdue-tickets",
            exporter,
            token => reports.GetOverdueTicketsAsync(pageRequest, token),
            cancellationToken).ConfigureAwait(false);
    }

    private Task<IActionResult> ExportAsync<T>(
        string reportName,
        string? format,
        Func<CancellationToken, Task<T>> getReport,
        CancellationToken cancellationToken)
    {
        if (!exporterResolver.TryResolve(format, out var exporter))
        {
            return Task.FromResult<IActionResult>(UnsupportedFormatResult());
        }

        return ExportWithExporterAsync(reportName, exporter!, getReport, cancellationToken);
    }

    private BadRequestObjectResult UnsupportedFormatResult() => BadRequest(new ProblemDetails
    {
        Status = StatusCodes.Status400BadRequest,
        Title = "Unsupported report format",
        Detail = "Supported formats are json and csv."
    });

    private async Task<IActionResult> ExportWithExporterAsync<T>(
        string reportName,
        IReportExporter exporter,
        Func<CancellationToken, Task<T>> getReport,
        CancellationToken cancellationToken)
    {
        var report = await getReport(cancellationToken).ConfigureAwait(false);
        var content = Encoding.UTF8.GetBytes(exporter.Export(report!));
        if (string.Equals(exporter.Format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            var preamble = Encoding.UTF8.GetPreamble();
            var contentWithPreamble = new byte[preamble.Length + content.Length];
            Buffer.BlockCopy(preamble, 0, contentWithPreamble, 0, preamble.Length);
            Buffer.BlockCopy(content, 0, contentWithPreamble, preamble.Length, content.Length);
            content = contentWithPreamble;
        }

        return File(content, exporter.ContentType, $"{reportName}.{exporter.Format}");
    }
}
