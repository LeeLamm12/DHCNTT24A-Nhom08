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
        var query = dbContext.Tickets.AsNoTracking();

        if (filter.ReporterId is not null)
        {
            var reporterId = filter.ReporterId.Value;
            query = query.Where(ticket => ticket.ReporterId == reporterId);
        }
        else if (filter.AssigneeId is not null && filter.IncludeNewUnassigned)
        {
            var assigneeId = filter.AssigneeId.Value;
            query = query.Where(ticket =>
                ticket.AssigneeId == assigneeId ||
                (ticket.Status == TicketStatus.New && ticket.AssigneeId == null));
        }
        else if (filter.AssigneeId is not null)
        {
            var assigneeId = filter.AssigneeId.Value;
            query = query.Where(ticket => ticket.AssigneeId == assigneeId);
        }
        else if (filter.IncludeNewUnassigned)
        {
            query = query.Where(ticket => ticket.Status == TicketStatus.New && ticket.AssigneeId == null);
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
        var items = await query
            .OrderByDescending(ticket => ticket.CreatedAtUtc)
            .ThenByDescending(ticket => ticket.Id)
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
