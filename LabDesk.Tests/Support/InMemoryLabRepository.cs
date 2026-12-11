using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Tests.Support;

public sealed class InMemoryLabRepository : ILabRepository
{
    private readonly List<Lab> _labs = [];

    public Task<Lab?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_labs.FirstOrDefault(lab => lab.Id == id));

    public Task<Lab?> GetByNameAsync(string name, CancellationToken cancellationToken = default) =>
        Task.FromResult(_labs.FirstOrDefault(lab => string.Equals(lab.Name, name, StringComparison.OrdinalIgnoreCase)));

    public Task<(IReadOnlyList<Lab> Items, int TotalCount)> ListAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Lab> query = _labs;
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(lab => lab.Name.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var results = query.OrderBy(lab => lab.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        return Task.FromResult(((IReadOnlyList<Lab>)results.Skip((page - 1) * pageSize).Take(pageSize).ToArray(), results.Length));
    }

    public Task<bool> HasMachinesAsync(Guid labId, CancellationToken cancellationToken = default) => Task.FromResult(false);

    public void Add(Lab lab) => _labs.Add(lab);

    public void Remove(Lab lab) => _labs.Remove(lab);
}
