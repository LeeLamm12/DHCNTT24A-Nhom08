using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LabDesk.Infrastructure.Persistence.Repositories;

public sealed class LabRepository(AppDbContext dbContext) : ILabRepository
{
    public Task<Lab?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Labs.FirstOrDefaultAsync(lab => lab.Id == id, cancellationToken);

    public Task<Lab?> GetByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        var escaped = LikePattern.Escape(name.Trim());
        return dbContext.Labs.FirstOrDefaultAsync(
            lab => EF.Functions.ILike(lab.Name, escaped, LikePattern.EscapeCharacter),
            cancellationToken);
    }

    public async Task<(IReadOnlyList<Lab> Items, int TotalCount)> ListAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Labs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = LikePattern.Contains(search.Trim());
            query = query.Where(lab => EF.Functions.ILike(lab.Name, pattern, LikePattern.EscapeCharacter));
        }

        var totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var skip = Math.Max(0, (page - 1) * pageSize);
        var items = await query
            .OrderBy(lab => lab.Name)
            .ThenBy(lab => lab.Id)
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (items, totalCount);
    }

    public Task<bool> HasMachinesAsync(Guid labId, CancellationToken cancellationToken = default) =>
        dbContext.Machines.AsNoTracking().AnyAsync(machine => machine.LabId == labId, cancellationToken);

    public void Add(Lab lab) => dbContext.Labs.Add(lab);

    public void Remove(Lab lab) => dbContext.Labs.Remove(lab);
}
