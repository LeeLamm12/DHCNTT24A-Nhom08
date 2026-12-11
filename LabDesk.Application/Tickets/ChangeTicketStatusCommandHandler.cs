using LabDesk.Application.Abstractions;
using LabDesk.Application.Common;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Tickets;

public sealed record ChangeTicketStatusCommand(Guid TicketId, TicketStatus Status, string? Note, Guid? AssigneeId);

public sealed class ChangeTicketStatusCommandHandler(
    ITicketRepository tickets,
    IUnitOfWork unitOfWork,
    ISlaPolicy slaPolicy,
    ICurrentUser currentUser,
    IUserDirectory users,
    ITicketEventPublisher events,
    TimeProvider clock)
{
    public async Task<TicketDto> HandleAsync(ChangeTicketStatusCommand command, CancellationToken cancellationToken = default)
    {
        var ticket = await tickets.GetByIdAsync(command.TicketId, cancellationToken).ConfigureAwait(false);
        if (ticket is null || !TicketPermissions.CanView(currentUser, ticket))
        {
            throw new NotFoundException("Không tìm thấy phiếu.");
        }

        TicketPermissions.EnsureCanTransition(currentUser, ticket, command.Status, command.AssigneeId);
        var oldStatus = ticket.Status;
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var note = command.Note ?? string.Empty;

        switch (command.Status)
        {
            case TicketStatus.Assigned:
                var assigneeId = command.AssigneeId ?? currentUser.UserId;
                if (!await users.IsInRoleAsync(assigneeId, Roles.Technician, cancellationToken).ConfigureAwait(false))
                {
                    throw new BusinessRuleException("Chỉ giao phiếu cho kỹ thuật viên.");
                }
                ticket.Assign(assigneeId, currentUser.UserId, nowUtc);
                break;
            case TicketStatus.InProgress when ticket.Status == TicketStatus.Resolved:
                ticket.Reopen(note, currentUser.UserId, nowUtc, slaPolicy.CalculateDueAt(ticket.Priority, nowUtc));
                break;
            case TicketStatus.InProgress:
                ticket.Start(currentUser.UserId, nowUtc);
                break;
            case TicketStatus.Resolved:
                ticket.Resolve(note, currentUser.UserId, nowUtc);
                break;
            case TicketStatus.Closed:
                ticket.Close(currentUser.UserId, nowUtc);
                break;
            case TicketStatus.Rejected:
                ticket.Reject(note, currentUser.UserId, nowUtc);
                break;
            case TicketStatus.Cancelled:
                ticket.Cancel(currentUser.UserId, nowUtc);
                break;
            default:
                throw new BusinessRuleException("Trạng thái đích không hợp lệ.");
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await events.PublishAsync(TicketEvent.StatusChanged(ticket, oldStatus, currentUser.UserId), cancellationToken)
            .ConfigureAwait(false);
        return ticket.ToDto();
    }
}
