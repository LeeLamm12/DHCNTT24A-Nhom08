using LabDesk.Domain.Entities;

namespace LabDesk.Domain.Interfaces;

public interface ITicketCommentRepository
{
    void Add(TicketComment comment);
    Task<(IReadOnlyList<TicketComment> Items, int TotalCount)> ListByTicketAsync(
        Guid ticketId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
