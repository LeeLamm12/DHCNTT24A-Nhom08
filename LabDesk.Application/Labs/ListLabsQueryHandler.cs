using LabDesk.Application.Common;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Labs;

public sealed record ListLabsQuery(string? Search, PageRequest PageRequest);

public sealed class ListLabsQueryHandler(ILabRepository labs)
{
    public async Task<PagedResult<LabDto>> HandleAsync(ListLabsQuery query, CancellationToken cancellationToken = default)
    {
        var (items, totalCount) = await labs.ListAsync(
            query.Search,
            query.PageRequest.Page,
            query.PageRequest.PageSize,
            cancellationToken).ConfigureAwait(false);

        return new PagedResult<LabDto>(items.Select(lab => lab.ToDto()).ToArray(),
            query.PageRequest.Page, query.PageRequest.PageSize, totalCount);
    }
}
