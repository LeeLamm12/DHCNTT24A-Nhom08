using LabDesk.Domain.Enums;

namespace LabDesk.Application.Machines.Qr;

public sealed record VerifiedQrDto(
    Guid MachineId,
    string MachineCode,
    Guid LabId,
    string LabName,
    MachineStatus Status);
