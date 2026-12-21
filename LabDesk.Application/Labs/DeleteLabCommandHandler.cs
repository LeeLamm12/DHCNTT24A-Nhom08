using LabDesk.Application.Common;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Labs;

public sealed record DeleteLabCommand(Guid Id);

public sealed class DeleteLabCommandHandler(ILabRepository labs, IUnitOfWork unitOfWork)
{
    public async Task HandleAsync(DeleteLabCommand command, CancellationToken cancellationToken = default)
    {
        var lab = await labs.GetByIdAsync(command.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException("Không tìm thấy phòng máy.");

        if (await labs.HasMachinesAsync(lab.Id, cancellationToken).ConfigureAwait(false))
        {
            throw new ConflictException("Không thể xóa phòng máy đang có máy.");
        }

        labs.Remove(lab);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
