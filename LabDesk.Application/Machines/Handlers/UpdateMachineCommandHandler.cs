using LabDesk.Application.Common;
using LabDesk.Application.Machines.Commands;
using LabDesk.Application.Machines.Dtos;
using LabDesk.Application.Machines.Mappings;
using LabDesk.Application.Machines.Validators;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Machines.Handlers;

public sealed class UpdateMachineCommandHandler(
    IMachineRepository machines, ILabRepository labs, IUnitOfWork unitOfWork)
{
    public async Task<MachineDto> HandleAsync(
        UpdateMachineCommand command, CancellationToken ct = default)
    {
        MachineIdValidator.Validate(command.MachineId);
        CreateMachineCommandValidator.ValidateCode(command.Code);
        MachineIdValidator.ValidateLabId(command.LabId);
        var code = command.Code.Trim();

        var machine = await machines.GetByIdAsync(command.MachineId, ct).ConfigureAwait(false)
            ?? throw new NotFoundException("Không tìm thấy máy.");

        if (machine.LabId != command.LabId &&
            await labs.GetByIdAsync(command.LabId, ct).ConfigureAwait(false) is null)
        {
            throw new NotFoundException("Không tìm thấy phòng máy.");
        }

        var existing = await machines.GetByCodeAsync(code, ct).ConfigureAwait(false);
        if (existing is not null && existing.Id != machine.Id)
        {
            throw new ConflictException("Mã máy đã tồn tại.");
        }

        machine.Update(code, command.LabId);
        await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
        return machine.ToDto();
    }
}
