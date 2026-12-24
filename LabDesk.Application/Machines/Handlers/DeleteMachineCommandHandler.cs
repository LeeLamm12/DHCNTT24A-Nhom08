using LabDesk.Application.Common;
using LabDesk.Application.Machines.Commands;
using LabDesk.Application.Machines.Validators;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Machines.Handlers;

public sealed class DeleteMachineCommandHandler(
    IMachineRepository machines, IUnitOfWork unitOfWork)
{
    public async Task HandleAsync(
        DeleteMachineCommand command, CancellationToken ct = default)
    {
        MachineIdValidator.Validate(command.MachineId);

        var machine = await machines.GetByIdAsync(command.MachineId, ct).ConfigureAwait(false)
            ?? throw new NotFoundException("Không tìm thấy máy.");

        if (await machines.HasTicketsAsync(machine.Id, ct).ConfigureAwait(false))
        {
            throw new ConflictException("Không thể xóa máy đã có phiếu.");
        }

        machines.Remove(machine);
        await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
    }
}
