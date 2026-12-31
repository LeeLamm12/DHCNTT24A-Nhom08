using System.ComponentModel.DataAnnotations;
using LabDesk.API.Security;
using LabDesk.Application.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LabDesk.API.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class ReportsController(ITicketReportQuery reports) : ControllerBase
{
    [HttpGet("ticket-summary")]
    [ProducesResponseType(typeof(TicketSummaryReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TicketSummaryReportDto>> GetTicketSummary(CancellationToken cancellationToken)
    {
        var report = await reports.GetTicketSummaryAsync(cancellationToken).ConfigureAwait(false);
        return Ok(report);
    }

    [HttpGet("top-machines")]
    [ProducesResponseType(typeof(IReadOnlyList<TopMachineReportDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<TopMachineReportDto>>> GetTopMachines(
        [FromQuery, Range(1, 100)] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        var report = await reports.GetTopMachinesByTicketCountAsync(limit, cancellationToken).ConfigureAwait(false);
        return Ok(report);
    }

    [HttpGet("overdue-tickets")]
    [ProducesResponseType(typeof(IReadOnlyList<OverdueTicketReportDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<OverdueTicketReportDto>>> GetOverdueTickets(
        CancellationToken cancellationToken)
    {
        var report = await reports.GetOverdueTicketsAsync(cancellationToken).ConfigureAwait(false);
        return Ok(report);
    }
}
