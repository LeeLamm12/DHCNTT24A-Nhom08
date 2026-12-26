using System.ComponentModel.DataAnnotations;
using LabDesk.API.Contracts;
using LabDesk.API.Security;
using LabDesk.Application.Common;
using LabDesk.Application.Labs;
using LabDesk.Domain.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LabDesk.API.Controllers;

[ApiController]
[Route("api/labs")]
[Authorize]
public sealed class LabsController(
    CreateLabCommandHandler createHandler,
    UpdateLabCommandHandler updateHandler,
    DeleteLabCommandHandler deleteHandler,
    GetLabByIdQueryHandler getHandler,
    ListLabsQueryHandler listHandler) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<LabDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<LabDto>>> List(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery, EnumDataType(typeof(LabSortBy))] LabSortBy sortBy = LabSortBy.Name,
        [FromQuery] bool descending = false,
        CancellationToken cancellationToken = default)
    {
        var result = await listHandler.HandleAsync(
            new ListLabsQuery(search, new PageRequest(page, pageSize), sortBy, descending), cancellationToken)
            .ConfigureAwait(false);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(LabDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LabDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await getHandler.HandleAsync(new GetLabByIdQuery(id), cancellationToken).ConfigureAwait(false));
    }

    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(LabDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LabDto>> Create(CreateLabRequest request, CancellationToken cancellationToken)
    {
        var lab = await createHandler.HandleAsync(
            new CreateLabCommand(request.Name, request.Location), cancellationToken).ConfigureAwait(false);
        return CreatedAtAction(nameof(Get), new { id = lab.Id }, lab);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(LabDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LabDto>> Update(
        Guid id,
        UpdateLabRequest request,
        CancellationToken cancellationToken)
    {
        var lab = await updateHandler.HandleAsync(
            new UpdateLabCommand(id, request.Name, request.Location), cancellationToken).ConfigureAwait(false);
        return Ok(lab);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await deleteHandler.HandleAsync(new DeleteLabCommand(id), cancellationToken).ConfigureAwait(false);
        return NoContent();
    }
}
