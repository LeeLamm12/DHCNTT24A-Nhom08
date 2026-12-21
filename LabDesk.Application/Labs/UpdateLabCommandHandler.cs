using LabDesk.Application.Common;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Labs;

public sealed record UpdateLabCommand(Guid Id, string Name, string? Location);

public sealed class UpdateLabCommandHandler(ILabRepository labs, IUnitOfWork unitOfWork)
{
    public async Task<LabDto> HandleAsync(UpdateLabCommand command, CancellationToken cancellationToken = default)
    {
        var lab = await labs.GetByIdAsync(command.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException("Không tìm thấy phòng máy.");

        var normalizedName = command.Name.Trim();
        var duplicate = await labs.GetByNameAsync(normalizedName, cancellationToken).ConfigureAwait(false);
        if (duplicate is not null && duplicate.Id != lab.Id)
        {
            throw new ConflictException("Tên phòng máy đã tồn tại.");
        }

        lab.Rename(command.Name, command.Location);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return lab.ToDto();
    }
}
