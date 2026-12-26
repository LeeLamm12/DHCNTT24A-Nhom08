using LabDesk.Domain.Entities;

namespace LabDesk.Application.Tickets;

public sealed record TicketCommentDto(
    Guid Id,
    Guid TicketId,
    Guid AuthorId,
    string Content,
    DateTime CreatedAt);

public static class TicketCommentMappings
{
    public static TicketCommentDto ToDto(this TicketComment comment) => new(
        comment.Id,
        comment.TicketId,
        comment.AuthorId,
        comment.Content,
        comment.CreatedAt);
}
