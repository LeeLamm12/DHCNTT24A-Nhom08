using System.ComponentModel.DataAnnotations;
using LabDesk.API.Contracts;
using LabDesk.API.Security;
using LabDesk.Application.Common;
using LabDesk.Application.Tickets;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LabDesk.API.Controllers;

[ApiController]
[Route("api/tickets")]
[Authorize]
public sealed class TicketsController(
    CreateTicketCommandHandler createHandler,
    ChangeTicketStatusCommandHandler changeStatusHandler,
    ChangeTicketPriorityCommandHandler changePriorityHandler,
    GetTicketByIdQueryHandler getHandler,
    ListTicketsQueryHandler listHandler,
    AddTicketCommentCommandHandler addCommentHandler,
    ListTicketCommentsQueryHandler listCommentsHandler) : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = Policies.Reporter)]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TicketDto>> Create(CreateTicketRequest request, CancellationToken cancellationToken)
    {
        var ticket = await createHandler.HandleAsync(new CreateTicketCommand(
            request.MachineId,
            request.Category,
            request.Priority,
            request.Title,
            request.Description), cancellationToken).ConfigureAwait(false);
        return CreatedAtAction(nameof(GetById), new { id = ticket.Id }, ticket);
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<TicketSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<TicketSummaryDto>>> List(
        [FromQuery] TicketStatus? status,
        [FromQuery] Priority? priority,
        [FromQuery] bool? overdue,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery, EnumDataType(typeof(TicketSortBy))] TicketSortBy sortBy = TicketSortBy.CreatedAt,
        [FromQuery] bool descending = true,
        [FromQuery] Guid? labId = null,
        [FromQuery] Guid? machineId = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        CancellationToken cancellationToken = default)
    {
        var result = await listHandler.HandleAsync(
            new ListTicketsQuery(status, priority, overdue, search, new PageRequest(page, pageSize), sortBy, descending,
                labId, machineId, from, to),
            cancellationToken)
            .ConfigureAwait(false);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await getHandler.HandleAsync(new GetTicketByIdQuery(id), cancellationToken).ConfigureAwait(false));
    }

    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TicketDto>> ChangeStatus(
        Guid id,
        ChangeTicketStatusRequest request,
        CancellationToken cancellationToken)
    {
        var ticket = await changeStatusHandler.HandleAsync(
            new ChangeTicketStatusCommand(id, request.Status, request.Note, request.AssigneeId), cancellationToken)
            .ConfigureAwait(false);
        return Ok(ticket);
    }

    [HttpPatch("{id:guid}")]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TicketDto>> ChangePriority(
        Guid id,
        ChangeTicketPriorityRequest request,
        CancellationToken cancellationToken)
    {
        var ticket = await changePriorityHandler.HandleAsync(
            new ChangeTicketPriorityCommand(id, request.Priority), cancellationToken).ConfigureAwait(false);
        return Ok(ticket);
    }

    [HttpPost("{id:guid}/comments")]
    [ProducesResponseType(typeof(TicketCommentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketCommentDto>> AddComment(
        Guid id,
        AddTicketCommentRequest request,
        CancellationToken cancellationToken)
    {
        var comment = await addCommentHandler
            .HandleAsync(new AddTicketCommentCommand(id, request.Content), cancellationToken)
            .ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, comment);
    }

    [HttpGet("{id:guid}/comments")]
    [ProducesResponseType(typeof(PagedResult<TicketCommentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<TicketCommentDto>>> ListComments(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await listCommentsHandler
            .HandleAsync(new ListTicketCommentsQuery(id, new PageRequest(page, pageSize)), cancellationToken)
            .ConfigureAwait(false);
        return Ok(result);
    }
}
