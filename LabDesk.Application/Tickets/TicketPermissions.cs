using LabDesk.Application.Common;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;

namespace LabDesk.Application.Tickets;

public static class TicketPermissions
{
    public static bool CanView(ICurrentUser user, Ticket ticket)
    {
        return user.Role switch
        {
            Roles.Admin => true,
            Roles.Student or Roles.Lecturer => ticket.ReporterId == user.UserId,
            Roles.Technician => ticket.AssigneeId == user.UserId ||
                                (ticket.Status == TicketStatus.New && ticket.AssigneeId is null),
            _ => false
        };
    }

    public static void EnsureCanTransition(
        ICurrentUser user,
        Ticket ticket,
        TicketStatus targetStatus,
        Guid? assigneeId = null)
    {
        var allowed = targetStatus switch
        {
            TicketStatus.Assigned => user.Role == Roles.Admin ||
                                     (user.Role == Roles.Technician && (assigneeId is null || assigneeId == user.UserId)),
            TicketStatus.InProgress when ticket.Status == TicketStatus.Resolved =>
                ticket.ReporterId == user.UserId,
            TicketStatus.InProgress or TicketStatus.Resolved =>
                user.Role == Roles.Technician && ticket.AssigneeId == user.UserId,
            TicketStatus.Closed => ticket.ReporterId == user.UserId || user.Role == Roles.Admin,
            TicketStatus.Rejected => user.Role is Roles.Admin or Roles.Technician,
            TicketStatus.Cancelled => ticket.ReporterId == user.UserId,
            _ => false
        };

        if (!allowed)
        {
            throw new ForbiddenException("Bạn không có quyền thực hiện thao tác này trên phiếu.");
        }
    }

    public static void EnsureCanChoosePriority(string role, Priority priority, bool isPriorityChange = false)
    {
        var allowed = role switch
        {
            Roles.Admin => true,
            Roles.Technician => isPriorityChange,
            Roles.Lecturer => (int)priority <= (int)Priority.High,
            Roles.Student => (int)priority <= (int)Priority.Normal,
            _ => false
        };

        if (!allowed)
        {
            throw new BusinessRuleException("Mức ưu tiên bạn chọn không được phép.");
        }
    }
}
