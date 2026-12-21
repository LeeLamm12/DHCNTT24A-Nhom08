using LabDesk.Domain.Enums;

namespace LabDesk.Domain.Entities;

public sealed class TicketHistory
{
    private TicketHistory() { }

    public Guid Id { get; private set; }
    public Guid TicketId { get; private set; }
    public TicketStatus? FromStatus { get; private set; }
    public TicketStatus ToStatus { get; private set; }
    public Guid ActorId { get; private set; }
    public string? Note { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }

    public static TicketHistory Create(
        Guid ticketId,
        TicketStatus? fromStatus,
        TicketStatus toStatus,
        Guid actorId,
        string? note,
        DateTime nowUtc)
    {
        return new TicketHistory
        {
            Id = Guid.NewGuid(),
            TicketId = ticketId,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            ActorId = actorId,
            Note = note,
            OccurredAtUtc = nowUtc
        };
    }
}
