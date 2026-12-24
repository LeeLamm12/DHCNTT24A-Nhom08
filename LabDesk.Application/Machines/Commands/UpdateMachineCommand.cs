namespace LabDesk.Application.Machines.Commands;

public sealed record UpdateMachineCommand(Guid MachineId, string Code, Guid LabId);
