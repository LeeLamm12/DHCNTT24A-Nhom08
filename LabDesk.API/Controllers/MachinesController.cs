using LabDesk.Application.Machines.Dtos;
using LabDesk.Application.Machines.Handlers;
using LabDesk.Application.Machines.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LabDesk.API.Controllers;

[ApiController]
[Authorize]
public sealed class MachinesController(
    GetMachineByIdQueryHandler getById,
    ListMachinesByLabQueryHandler listByLab) : ControllerBase
{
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
