namespace LabDesk.Application.Machines.Commands;

public sealed record CreateMachineCommand(string Code, Guid LabId);
