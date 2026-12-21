using LabDesk.Application.Common;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Labs;

public sealed record CreateLabCommand(string Name, string? Location);

public sealed class CreateLabCommandHandler(ILabRepository labs, IUnitOfWork unitOfWork)
{
    public async Task<LabDto> HandleAsync(CreateLabCommand command, CancellationToken cancellationToken = default)
    {
        var normalizedName = command.Name.Trim();
        if (await labs.GetByNameAsync(normalizedName, cancellationToken).ConfigureAwait(false) is not null)
        {
            throw new ConflictException("Tên phòng máy đã tồn tại.");
        }

        var lab = Lab.Create(command.Name, command.Location);
        labs.Add(lab);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return lab.ToDto();
    }
}
