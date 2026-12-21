using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;
using LabDesk.Domain.Queries;

namespace LabDesk.Tests.Support;

public sealed class InMemoryTicketRepository : ITicketRepository
{
    private readonly List<Ticket> _tickets = [];

    public Task<Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_tickets.FirstOrDefault(ticket => ticket.Id == id));

    public void Add(Ticket ticket) => _tickets.Add(ticket);

    public Task<int> CountOpenByReporterAsync(Guid reporterId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_tickets.Count(ticket => ticket.ReporterId == reporterId && ticket.IsOpen));

    public Task<bool> ExistsOpenAsync(Guid machineId, IssueCategory category, CancellationToken cancellationToken = default) =>
        Task.FromResult(_tickets.Any(ticket => ticket.MachineId == machineId && ticket.Category == category && ticket.IsOpen));

    public Task<(IReadOnlyList<Ticket> Items, int TotalCount)> ListAsync(
        TicketQueryFilter filter,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Ticket> query = _tickets;
        if (filter.ReporterId is not null)
        {
            query = query.Where(ticket => ticket.ReporterId == filter.ReporterId);
        }
        else if (filter.AssigneeId is not null || filter.IncludeNewUnassigned)
        {
            query = query.Where(ticket => ticket.AssigneeId == filter.AssigneeId ||
                (filter.IncludeNewUnassigned && ticket.Status == TicketStatus.New && ticket.AssigneeId is null));
        }

        if (filter.Status is not null) query = query.Where(ticket => ticket.Status == filter.Status);
        if (filter.Priority is not null) query = query.Where(ticket => ticket.Priority == filter.Priority);
        if (filter.IsOverdue is not null) query = query.Where(ticket => ticket.IsOverdue == filter.IsOverdue);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            query = query.Where(ticket => ticket.Code.Contains(filter.Search, StringComparison.OrdinalIgnoreCase) ||
                                          ticket.Title.Contains(filter.Search, StringComparison.OrdinalIgnoreCase));
        }

        var results = query.OrderByDescending(ticket => ticket.CreatedAtUtc).ToArray();
        var page = results.Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToArray();
        return Task.FromResult(((IReadOnlyList<Ticket>)page, results.Length));
    }

    public Task<bool> HasTicketsForMachineAsync(Guid machineId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_tickets.Any(ticket => ticket.MachineId == machineId));

    public Task<IReadOnlyList<Ticket>> GetOverdueCandidatesAsync(DateTime nowUtc, CancellationToken cancellationToken = default) =>
        Task.FromResult((IReadOnlyList<Ticket>)_tickets.Where(ticket => ticket.IsOpen && !ticket.IsOverdue && ticket.DueAtUtc < nowUtc).ToArray());

    public Task<IReadOnlyList<Ticket>> GetResolvedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default) =>
        Task.FromResult((IReadOnlyList<Ticket>)_tickets.Where(ticket => ticket.Status == TicketStatus.Resolved && ticket.ResolvedAtUtc < cutoffUtc).ToArray());
}
