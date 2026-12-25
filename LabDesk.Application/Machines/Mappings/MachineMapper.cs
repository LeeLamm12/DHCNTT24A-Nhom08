using LabDesk.Application.Machines.Dtos;
using LabDesk.Domain.Entities;

namespace LabDesk.Application.Machines.Mappings;

public static class MachineMapper
{
    public static MachineDto ToDto(this Machine machine) =>
        new(machine.Id, machine.Code, machine.LabId, machine.Status, machine.QrVersion);

    public static List<MachineDto> ToDtoList(this IEnumerable<Machine> machines) =>
        machines.Select(ToDto).ToList();
}
