using LabDesk.Application.Common;
using LabDesk.Application.Machines.Commands;
using LabDesk.Application.Machines.Dtos;
using LabDesk.Application.Machines.Mappings;
using LabDesk.Application.Machines.Validators;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Machines.Handlers;

public sealed class CreateMachineCommandHandler(
    IMachineRepository machines, ILabRepository labs, IUnitOfWork unitOfWork)
{
    public async Task<MachineDto> HandleAsync(
        CreateMachineCommand command, CancellationToken ct = default)
    {
        CreateMachineCommandValidator.Validate(command);
        var code = command.Code.Trim();

        if (await labs.GetByIdAsync(command.LabId, ct).ConfigureAwait(false) is null)
        {
            throw new NotFoundException("Không tìm thấy phòng máy.");
        }

        if (await machines.GetByCodeAsync(code, ct).ConfigureAwait(false) is not null)
        {
            throw new ConflictException("Mã máy đã tồn tại.");
        }

        var machine = Machine.Create(code, command.LabId);
        machines.Add(machine);
        await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
        return machine.ToDto();
    }
}
