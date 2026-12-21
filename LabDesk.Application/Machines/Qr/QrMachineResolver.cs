using LabDesk.Application.Abstractions;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Machines.Qr;

public enum QrMachineStatus
{
    InvalidToken,
    MachineNotFound,
    VersionMismatch,
    Success
}

public sealed record QrMachineResult(QrMachineStatus Status, Machine? Machine = null);

public sealed class QrMachineResolver(
    IQrTokenService tokens,
    IMachineRepository machines)
{
    public async Task<QrMachineResult> ResolveAsync(
        VerifyQrQuery query, CancellationToken ct = default)
    {
        if (!VerifyQrQueryValidator.IsValid(query) ||
            !tokens.TryValidate(query.Token, out var machineId, out var version))
            return new(QrMachineStatus.InvalidToken);

        var machine = await machines.GetByIdAsync(machineId, ct);
        if (machine is null)
            return new(QrMachineStatus.MachineNotFound);

        if (version != machine.QrVersion)
            return new(QrMachineStatus.VersionMismatch);

        return new(QrMachineStatus.Success, machine);
    }
}
