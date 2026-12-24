using LabDesk.Application.Common;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Tickets;

public sealed record ChangeTicketPriorityCommand(Guid TicketId, Domain.Enums.Priority Priority);

public sealed class ChangeTicketPriorityCommandHandler(
    ITicketRepository tickets,
    IUnitOfWork unitOfWork,
    ISlaPolicy slaPolicy,
    ICurrentUser currentUser,
    TimeProvider clock)
{
    public async Task<TicketDto> HandleAsync(
        ChangeTicketPriorityCommand command,
        CancellationToken cancellationToken = default)
    {
        var ticket = await tickets.GetByIdAsync(command.TicketId, cancellationToken).ConfigureAwait(false);
        if (ticket is null || !TicketPermissions.CanView(currentUser, ticket))
        {
            throw new NotFoundException("Không tìm thấy phiếu.");
        }

        if (currentUser.Role is not (Roles.Admin or Roles.Technician))
        {
            throw new ForbiddenException("Chỉ Admin hoặc kỹ thuật viên mới được đổi mức ưu tiên.");
        }

        TicketPermissions.EnsureCanChoosePriority(currentUser.Role, command.Priority, isPriorityChange: true);
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        ticket.ChangePriority(command.Priority, slaPolicy.CalculateDueAt(command.Priority, nowUtc), currentUser.UserId, nowUtc);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ticket.ToDto();
    }
}
