using LabDesk.Application.Machines.Qr;
using LabDesk.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LabDesk.API.Controllers;

[ApiController]
[Route("api")]
public sealed class QrCodesController(
    IssueMachineQrCommandHandler issueHandler,
    ResolveMachineQrQueryHandler resolveHandler) : ControllerBase
{
    [HttpPost("machines/{id:guid}/qr-codes")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(typeof(IssuedQrDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Issue(Guid id, CancellationToken ct)
    {
        var issued = await issueHandler.HandleAsync(new IssueQrCommand(id), ct);
        return CreatedAtAction(nameof(Resolve), new { token = issued.Token }, issued);
    }

    [HttpGet("qr-codes/{token}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(VerifiedQrDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Resolve(string token, CancellationToken ct)
    {
        var verified = await resolveHandler.HandleAsync(new VerifyQrQuery(token), ct);
        return Ok(verified);
    }
}
