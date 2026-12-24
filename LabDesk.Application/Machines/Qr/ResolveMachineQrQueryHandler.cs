using LabDesk.Application.Common;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Machines.Qr;

public sealed class ResolveMachineQrQueryHandler(
    QrMachineResolver resolver,
    ILabRepository labs)
{
    public async Task<VerifiedQrDto> HandleAsync(
        VerifyQrQuery query, CancellationToken ct = default)
    {
        var result = await resolver.ResolveAsync(query, ct);
        var machine = result.Status switch
        {
            QrMachineStatus.InvalidToken => throw new BusinessRuleException("Mã QR không hợp lệ."),
            QrMachineStatus.VersionMismatch => throw new BusinessRuleException("Mã QR đã hết hiệu lực."),
            QrMachineStatus.MachineNotFound => throw new NotFoundException("Không tìm thấy máy."),
            QrMachineStatus.Success when result.Machine is not null => result.Machine,
            _ => throw new InvalidOperationException("Kết quả xác minh QR không hợp lệ.")
        };

        var lab = await labs.GetByIdAsync(machine.LabId, ct)
            ?? throw new NotFoundException("Không tìm thấy phòng máy.");

        return new VerifiedQrDto(machine.Id, machine.Code, machine.LabId, lab.Name, machine.Status);
    }
}
