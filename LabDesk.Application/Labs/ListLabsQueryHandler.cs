using LabDesk.Application.Common;
using LabDesk.Domain.Interfaces;
using LabDesk.Domain.Queries;

namespace LabDesk.Application.Labs;

public sealed record ListLabsQuery(
    string? Search,
    PageRequest PageRequest,
    LabSortBy SortBy = LabSortBy.Name,
    bool Descending = false);

public sealed class ListLabsQueryHandler(ILabRepository labs)
{
    public async Task<PagedResult<LabDto>> HandleAsync(ListLabsQuery query, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(query.SortBy))
        {
            throw new ArgumentOutOfRangeException(nameof(query), query.SortBy, "Invalid lab sort option.");
        }

        var (items, totalCount) = await labs.ListAsync(
            query.Search,
            query.PageRequest.Page,
            query.PageRequest.PageSize,
            query.SortBy,
            query.Descending,
            cancellationToken).ConfigureAwait(false);

        return new PagedResult<LabDto>(items.Select(lab => lab.ToDto()).ToArray(),
            query.PageRequest.Page, query.PageRequest.PageSize, totalCount);
    }
}
