using LabDesk.API.Security;
using LabDesk.API.Contracts;
using LabDesk.Application.Machines.Commands;
using LabDesk.Application.Machines.Dtos;
using LabDesk.Application.Machines.Handlers;
using LabDesk.Application.Machines.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LabDesk.API.Controllers;

[ApiController]
[Authorize]
public sealed class MachinesController(
    CreateMachineCommandHandler create,
    GetMachineByIdQueryHandler getById,
    ListMachinesByLabQueryHandler listByLab) : ControllerBase
{
    [HttpPost("api/machines")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(MachineDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MachineDto>> Create(
        CreateMachineRequest request, CancellationToken ct)
    {
        var machine = await create.HandleAsync(
            new CreateMachineCommand(request.Code, request.LabId), ct);
        return CreatedAtAction(nameof(GetById), new { id = machine.Id }, machine);
    }

    [HttpGet("api/machines/{id:guid}")]
    public async Task<ActionResult<MachineDto>> GetById(Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty)
            return BadRequest();

        var machine = await getById.HandleAsync(new GetMachineByIdQuery(id), ct);
        return machine is null ? NotFound() : Ok(machine);
    }

    [HttpGet("api/labs/{labId:guid}/machines")]
    public async Task<ActionResult<IReadOnlyList<MachineDto>>> ListByLab(Guid labId, CancellationToken ct)
    {
        if (labId == Guid.Empty)
            return BadRequest();

        var machines = await listByLab.HandleAsync(new ListMachinesByLabQuery(labId), ct);
        return Ok(machines);
    }
}
