using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Queries;

namespace LabDesk.Domain.Interfaces;

public interface ITicketRepository
{
    Task<Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Ticket?> GetByIdAsync(Guid id, TicketAccessScope accessScope, CancellationToken cancellationToken = default);
    void Add(Ticket ticket);
    Task<int> CountOpenByReporterAsync(Guid reporterId, CancellationToken cancellationToken = default);
    Task<bool> ExistsOpenAsync(Guid machineId, IssueCategory category, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Ticket> Items, int TotalCount)> ListAsync(
        TicketQueryFilter filter,
        CancellationToken cancellationToken = default);
    Task<bool> HasTicketsForMachineAsync(Guid machineId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Ticket>> GetOverdueCandidatesAsync(DateTime nowUtc, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Ticket>> GetResolvedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default);
}
