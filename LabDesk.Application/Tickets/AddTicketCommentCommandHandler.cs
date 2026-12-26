using LabDesk.Application.Common;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Tickets;

public sealed record AddTicketCommentCommand(Guid TicketId, string Content);

public sealed class AddTicketCommentCommandHandler(
    ITicketRepository tickets,
    ITicketCommentRepository comments,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<TicketCommentDto> HandleAsync(
        AddTicketCommentCommand command,
        CancellationToken cancellationToken = default)
    {
        var ticket = await tickets.GetByIdAsync(command.TicketId, cancellationToken).ConfigureAwait(false);
        if (ticket is null || !TicketPermissions.CanView(currentUser, ticket))
        {
            throw new NotFoundException("Không tìm thấy phiếu.");
        }

        var comment = TicketComment.Create(
            ticket.Id,
            currentUser.UserId,
            command.Content,
            clock.GetUtcNow().UtcDateTime);

        comments.Add(comment);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return comment.ToDto();
    }
}
