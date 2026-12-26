using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LabDesk.Infrastructure.Persistence.Repositories;

public sealed class TicketCommentRepository(AppDbContext dbContext) : ITicketCommentRepository
{
    public void Add(TicketComment comment) => dbContext.TicketComments.Add(comment);

    public async Task<(IReadOnlyList<TicketComment> Items, int TotalCount)> ListByTicketAsync(
        Guid ticketId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.TicketComments
            .AsNoTracking()
            .Where(comment => comment.TicketId == ticketId);

        var totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var skip = Math.Max(0, (page - 1) * pageSize);
        var items = await query
            .OrderBy(comment => comment.CreatedAt)
            .ThenBy(comment => comment.Id)
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (items, totalCount);
    }
}
