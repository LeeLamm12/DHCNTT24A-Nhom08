using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;
using LabDesk.Domain.Queries;
using Microsoft.EntityFrameworkCore;

namespace LabDesk.Infrastructure.Persistence.Repositories;

public sealed class TicketRepository(AppDbContext dbContext) : ITicketRepository
{
    private static readonly TicketStatus[] OpenStatuses =
    [
        TicketStatus.New,
        TicketStatus.Assigned,
        TicketStatus.InProgress
    ];

    public Task<Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Tickets
            .Include(ticket => ticket.History.OrderBy(history => history.OccurredAtUtc))
            .FirstOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);

    public Task<Ticket?> GetByIdAsync(
        Guid id,
        TicketAccessScope accessScope,
        CancellationToken cancellationToken = default) =>
        accessScope.ApplyTo(dbContext.Tickets)
            .Include(ticket => ticket.History.OrderBy(history => history.OccurredAtUtc))
            .FirstOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);

    public void Add(Ticket ticket) => dbContext.Tickets.Add(ticket);

    public Task<int> CountOpenByReporterAsync(Guid reporterId, CancellationToken cancellationToken = default) =>
        dbContext.Tickets
            .AsNoTracking()
            .CountAsync(
                ticket => ticket.ReporterId == reporterId && OpenStatuses.Contains(ticket.Status),
                cancellationToken);

    public Task<bool> ExistsOpenAsync(
        Guid machineId,
        IssueCategory category,
        CancellationToken cancellationToken = default) =>
        dbContext.Tickets
            .AsNoTracking()
            .AnyAsync(
                ticket => ticket.MachineId == machineId &&
                          ticket.Category == category &&
                          OpenStatuses.Contains(ticket.Status),
                cancellationToken);

    public async Task<(IReadOnlyList<Ticket> Items, int TotalCount)> ListAsync(
        TicketQueryFilter filter,
        CancellationToken cancellationToken = default)
    {
        var query = filter.AccessScope.ApplyTo(dbContext.Tickets.AsNoTracking());

        if (filter.LabId is not null)
        {
            var labId = filter.LabId.Value;
            var machineIds = dbContext.Machines.Where(machine => machine.LabId == labId).Select(machine => machine.Id);
            query = query.Where(ticket => machineIds.Contains(ticket.MachineId));
        }

        if (filter.MachineId is not null)
        {
            var machineId = filter.MachineId.Value;
            query = query.Where(ticket => ticket.MachineId == machineId);
        }

        if (filter.CreatedAtFromUtc is not null)
        {
            var fromUtc = filter.CreatedAtFromUtc.Value;
            query = query.Where(ticket => ticket.CreatedAtUtc >= fromUtc);
        }

        if (filter.CreatedAtToUtc is not null)
        {
            var toUtc = filter.CreatedAtToUtc.Value;
            query = query.Where(ticket => ticket.CreatedAtUtc < toUtc);
        }

        if (filter.Status is not null)
        {
            var status = filter.Status.Value;
            query = query.Where(ticket => ticket.Status == status);
        }

        if (filter.Priority is not null)
        {
            var priority = filter.Priority.Value;
            query = query.Where(ticket => ticket.Priority == priority);
        }

        if (filter.IsOverdue is not null)
        {
            var isOverdue = filter.IsOverdue.Value;
            query = query.Where(ticket => ticket.IsOverdue == isOverdue);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = LikePattern.Contains(filter.Search.Trim());
            query = query.Where(ticket =>
                EF.Functions.ILike(ticket.Code, pattern, LikePattern.EscapeCharacter) ||
                EF.Functions.ILike(ticket.Title, pattern, LikePattern.EscapeCharacter));
        }

        var totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var skip = Math.Max(0, (filter.Page - 1) * filter.PageSize);
        var orderedQuery = (filter.SortBy, filter.Descending) switch
        {
            (TicketSortBy.CreatedAt, true) => query.OrderByDescending(ticket => ticket.CreatedAtUtc)
                .ThenByDescending(ticket => ticket.Id),
            (TicketSortBy.CreatedAt, false) => query.OrderBy(ticket => ticket.CreatedAtUtc)
                .ThenBy(ticket => ticket.Id),
            (TicketSortBy.DueAt, true) => query.OrderByDescending(ticket => ticket.DueAtUtc)
                .ThenByDescending(ticket => ticket.Id),
            (TicketSortBy.DueAt, false) => query.OrderBy(ticket => ticket.DueAtUtc)
                .ThenBy(ticket => ticket.Id),
            (TicketSortBy.Priority, true) => query.OrderByDescending(ticket =>
                    ticket.Priority == Priority.Critical ? 3 :
                    ticket.Priority == Priority.High ? 2 :
                    ticket.Priority == Priority.Normal ? 1 : 0)
                .ThenByDescending(ticket => ticket.Id),
            (TicketSortBy.Priority, false) => query.OrderBy(ticket =>
                    ticket.Priority == Priority.Critical ? 3 :
                    ticket.Priority == Priority.High ? 2 :
                    ticket.Priority == Priority.Normal ? 1 : 0)
                .ThenBy(ticket => ticket.Id),
            _ => throw new ArgumentOutOfRangeException(nameof(filter), filter.SortBy, "Invalid ticket sort option.")
        };

        var items = await orderedQuery
            .Skip(skip)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (items, totalCount);
    }

    public Task<bool> HasTicketsForMachineAsync(Guid machineId, CancellationToken cancellationToken = default) =>
        dbContext.Tickets.AsNoTracking().AnyAsync(ticket => ticket.MachineId == machineId, cancellationToken);

    public async Task<IReadOnlyList<Ticket>> GetOverdueCandidatesAsync(
        DateTime nowUtc,
        CancellationToken cancellationToken = default) =>
        await dbContext.Tickets
            .Where(ticket =>
                OpenStatuses.Contains(ticket.Status) &&
                !ticket.IsOverdue &&
                ticket.DueAtUtc < nowUtc)
            .OrderBy(ticket => ticket.DueAtUtc)
            .ThenBy(ticket => ticket.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Ticket>> GetResolvedBeforeAsync(
        DateTime cutoffUtc,
        CancellationToken cancellationToken = default) =>
        await dbContext.Tickets
            .Where(ticket =>
                ticket.Status == TicketStatus.Resolved &&
                ticket.ResolvedAtUtc < cutoffUtc)
            .OrderBy(ticket => ticket.ResolvedAtUtc)
            .ThenBy(ticket => ticket.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
