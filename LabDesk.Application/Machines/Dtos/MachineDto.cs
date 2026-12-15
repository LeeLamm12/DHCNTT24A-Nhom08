using LabDesk.Domain.Enums;

namespace LabDesk.Application.Machines.Dtos;

public sealed record MachineDto(
    Guid Id,
    string Code,
    Guid LabId,
    MachineStatus Status,
    int QrVersion);
