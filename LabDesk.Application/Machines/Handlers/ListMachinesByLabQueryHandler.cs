using LabDesk.Application.Machines.Dtos;
using LabDesk.Application.Machines.Mappings;
using LabDesk.Application.Machines.Queries;
using LabDesk.Application.Machines.Validators;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Machines.Handlers;

public sealed class ListMachinesByLabQueryHandler(IMachineRepository repository)
{
    public async Task<IReadOnlyList<MachineDto>> HandleAsync(
        ListMachinesByLabQuery query, CancellationToken ct = default)
    {
        MachineQueryValidator.Validate(query);

        var machines = await repository.ListByLabAsync(query.LabId, ct);
        return machines.ToDtoList();
    }
}
