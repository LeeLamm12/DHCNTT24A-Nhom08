using LabDesk.Application.Abstractions;
using LabDesk.Application.Common;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace LabDesk.Application.Tickets;

public sealed record CreateTicketCommand(
    Guid MachineId,
    Domain.Enums.IssueCategory Category,
    Domain.Enums.Priority Priority,
    string Title,
    string Description);

public sealed class CreateTicketCommandHandler(
    IMachineRepository machines,
    ITicketRepository tickets,
    IUnitOfWork unitOfWork,
    ISlaPolicy slaPolicy,
    ICurrentUser currentUser,
    ITicketEventPublisher events,
    TimeProvider clock,
    ILogger<CreateTicketCommandHandler> logger)
{
    public async Task<TicketDto> HandleAsync(CreateTicketCommand command, CancellationToken cancellationToken = default)
    {
        var machine = await machines.GetByIdAsync(command.MachineId, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException("Không tìm thấy máy.");

        if (!machine.CanReceiveTicket())
        {
            throw new BusinessRuleException("Máy đã ngừng sử dụng, không nhận phiếu mới.");
        }

        TicketPermissions.EnsureCanChoosePriority(currentUser.Role, command.Priority);
        if (await tickets.CountOpenByReporterAsync(currentUser.UserId, cancellationToken).ConfigureAwait(false) >= 5)
        {
            throw new BusinessRuleException("Bạn đang có 5 phiếu chưa xử lý xong.");
        }

        if (await tickets.ExistsOpenAsync(machine.Id, command.Category, cancellationToken).ConfigureAwait(false))
        {
            throw new ConflictException("Máy này đã có phiếu đang mở cùng loại sự cố.");
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var dueAtUtc = slaPolicy.CalculateDueAt(command.Priority, nowUtc);
        var ticket = Ticket.Create(machine.Id, currentUser.UserId, command.Category, command.Priority,
            command.Title, command.Description, nowUtc, dueAtUtc);

        tickets.Add(ticket);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await events.PublishAsync(TicketEvent.Created(ticket), cancellationToken).ConfigureAwait(false);
        logger.LogInformation("Ticket {TicketCode} created for machine {MachineCode}", ticket.Code, machine.Code);
        return ticket.ToDto();
    }
}
