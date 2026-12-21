using LabDesk.Application.Common;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Labs;

public sealed record GetLabByIdQuery(Guid Id);

public sealed class GetLabByIdQueryHandler(ILabRepository labs)
{
    public async Task<LabDto> HandleAsync(GetLabByIdQuery query, CancellationToken cancellationToken = default)
    {
        var lab = await labs.GetByIdAsync(query.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException("Không tìm thấy phòng máy.");

        return lab.ToDto();
    }
}
