using LabDesk.Application.Common;
using LabDesk.Application.Machines.Commands;
using LabDesk.Application.Machines.Dtos;
using LabDesk.Application.Machines.Mappings;
using LabDesk.Application.Machines.Validators;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Machines.Handlers;

public sealed class RetireMachineCommandHandler(
    IMachineRepository machines, IUnitOfWork unitOfWork)
{
    public async Task<MachineDto> HandleAsync(
        RetireMachineCommand command, CancellationToken ct = default)
    {
        MachineIdValidator.Validate(command.MachineId);

        var machine = await machines.GetByIdAsync(command.MachineId, ct).ConfigureAwait(false)
            ?? throw new NotFoundException("Không tìm thấy máy.");

        machine.Retire();
        await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
        return machine.ToDto();
    }
}
