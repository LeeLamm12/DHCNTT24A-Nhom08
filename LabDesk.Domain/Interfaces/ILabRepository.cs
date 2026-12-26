using LabDesk.Domain.Entities;
using LabDesk.Domain.Queries;

namespace LabDesk.Domain.Interfaces;

public interface ILabRepository
{
    Task<Lab?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Lab?> GetByNameAsync(string name, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Lab> Items, int TotalCount)> ListAsync(
        string? search,
        int page,
        int pageSize,
        LabSortBy sortBy = LabSortBy.Name,
        bool descending = false,
        CancellationToken cancellationToken = default);
    Task<bool> HasMachinesAsync(Guid labId, CancellationToken cancellationToken = default);
    void Add(Lab lab);
    void Remove(Lab lab);
}
