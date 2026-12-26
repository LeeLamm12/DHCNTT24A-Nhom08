namespace LabDesk.Domain.Entities;

public sealed class TicketComment
{
    public const int MaxContentLength = 1000;

    private TicketComment() { }

    public Guid Id { get; private set; }
    public Guid TicketId { get; private set; }
    public Guid AuthorId { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }

    public static TicketComment Create(Guid ticketId, Guid authorId, string content, DateTime createdAt)
    {
        if (ticketId == Guid.Empty)
        {
            throw new ArgumentException("Ticket ID cannot be empty.", nameof(ticketId));
        }

        if (authorId == Guid.Empty)
        {
            throw new ArgumentException("Author ID cannot be empty.", nameof(authorId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        var normalizedContent = content.Trim();
        if (normalizedContent.Length > MaxContentLength)
        {
            throw new ArgumentException(
                $"Nội dung bình luận tối đa {MaxContentLength} ký tự.",
                nameof(content));
        }

        return new TicketComment
        {
            Id = Guid.NewGuid(),
            TicketId = ticketId,
            AuthorId = authorId,
            Content = normalizedContent,
            CreatedAt = createdAt
        };
    }
}
