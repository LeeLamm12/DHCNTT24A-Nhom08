using LabDesk.Application.Machines.Dtos;
using LabDesk.Application.Machines.Mappings;
using LabDesk.Application.Machines.Queries;
using LabDesk.Application.Machines.Validators;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Machines.Handlers;

public sealed class GetMachineByIdQueryHandler(IMachineRepository repository)
{
    public async Task<MachineDto?> HandleAsync(
        GetMachineByIdQuery query, CancellationToken ct = default)
    {
        MachineQueryValidator.Validate(query);

        var machine = await repository.GetByIdAsync(query.MachineId, ct);

        // TODO: Throw the shared NotFoundException for HTTP 404 when available.
        return machine?.ToDto();
    }
}
