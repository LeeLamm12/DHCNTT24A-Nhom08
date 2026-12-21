using LabDesk.Application.Machines.Dtos;
using LabDesk.Application.Machines.Mappings;
using LabDesk.Application.Machines.Queries;
using LabDesk.Application.Machines.Validators;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Machines.Handlers;

public sealed class GetMachineByCodeQueryHandler(IMachineRepository repository)
{
    public async Task<MachineDto?> HandleAsync(
        GetMachineByCodeQuery query, CancellationToken ct = default)
    {
        MachineQueryValidator.Validate(query);

        var machine = await repository.GetByCodeAsync(query.Code.Trim(), ct);

        return machine?.ToDto();
    }
}
