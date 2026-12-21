using LabDesk.Domain.Enums;

namespace LabDesk.Domain.Entities;

public sealed class Ticket
{
    private static readonly Dictionary<TicketStatus, TicketStatus[]> Allowed = new()
    {
        [TicketStatus.New] = [TicketStatus.Assigned, TicketStatus.Rejected, TicketStatus.Cancelled],
        [TicketStatus.Assigned] = [TicketStatus.Assigned, TicketStatus.InProgress, TicketStatus.Rejected, TicketStatus.Cancelled],
        [TicketStatus.InProgress] = [TicketStatus.Resolved, TicketStatus.Rejected],
        [TicketStatus.Resolved] = [TicketStatus.Closed, TicketStatus.InProgress],
        [TicketStatus.Closed] = [],
        [TicketStatus.Rejected] = [],
        [TicketStatus.Cancelled] = []
    };

    private readonly List<TicketHistory> _history = [];

    private Ticket() { }

    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public Guid MachineId { get; private set; }
    public Guid ReporterId { get; private set; }
    public Guid? AssigneeId { get; private set; }
    public IssueCategory Category { get; private set; }
    public Priority Priority { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public TicketStatus Status { get; private set; } = TicketStatus.New;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime DueAtUtc { get; private set; }
    public DateTime? ResolvedAtUtc { get; private set; }
    public bool IsOverdue { get; private set; }
    public DateTime? OverdueAtUtc { get; private set; }
    public int ReopenCount { get; private set; }
    public IReadOnlyList<TicketHistory> History => _history.AsReadOnly();
    public bool IsOpen => Status is TicketStatus.New or TicketStatus.Assigned or TicketStatus.InProgress;

    public static Ticket Create(
        Guid machineId,
        Guid reporterId,
        IssueCategory category,
        Priority priority,
        string title,
        string description,
        DateTime nowUtc,
        DateTime dueAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        if (title.Length > 150)
        {
            throw new ArgumentException("Tiêu đề tối đa 150 ký tự.", nameof(title));
        }

        if (!Enum.IsDefined(category))
        {
            throw new ArgumentOutOfRangeException(nameof(category));
        }

        if (!Enum.IsDefined(priority))
        {
            throw new ArgumentOutOfRangeException(nameof(priority));
        }

        if (dueAtUtc <= nowUtc)
        {
            throw new ArgumentException("Hạn xử lý phải sau lúc tạo.", nameof(dueAtUtc));
        }

        var id = Guid.NewGuid();
        var suffix = id.ToString("N")[..6].ToUpperInvariant();
        var ticket = new Ticket
        {
            Id = id,
            Code = $"LD-{nowUtc:yyyyMMdd}-{suffix}",
            MachineId = machineId,
            ReporterId = reporterId,
            Category = category,
            Priority = priority,
            Title = title,
            Description = description,
            CreatedAtUtc = nowUtc,
            DueAtUtc = dueAtUtc
        };

        ticket._history.Add(TicketHistory.Create(id, null, TicketStatus.New, reporterId, null, nowUtc));
        return ticket;
    }

    public void Assign(Guid assigneeId, Guid actorId, DateTime nowUtc)
    {
        MoveTo(TicketStatus.Assigned, actorId, null, nowUtc);
        AssigneeId = assigneeId;
    }

    public void Start(Guid actorId, DateTime nowUtc)
    {
        if (Status != TicketStatus.Assigned)
        {
            throw new InvalidOperationException("Chỉ phiếu đã giao mới bắt đầu xử lý được.");
        }

        MoveTo(TicketStatus.InProgress, actorId, null, nowUtc);
    }

    public void Resolve(string note, Guid actorId, DateTime nowUtc)
    {
        RequireReason(note, "ghi chú xử lý");
        MoveTo(TicketStatus.Resolved, actorId, note, nowUtc);
        ResolvedAtUtc = nowUtc;
    }

    public void Close(Guid actorId, DateTime nowUtc)
    {
        MoveTo(TicketStatus.Closed, actorId, null, nowUtc);
    }

    public void Reopen(string reason, Guid actorId, DateTime nowUtc, DateTime newDueUtc)
    {
        RequireReason(reason, "lý do mở lại");

        if (Status != TicketStatus.Resolved)
        {
            throw new InvalidOperationException("Chỉ phiếu đã xử lý xong mới mở lại được.");
        }

        if (ReopenCount >= 2)
        {
            throw new InvalidOperationException("Phiếu đã mở lại tối đa 2 lần.");
        }

        if (newDueUtc <= nowUtc)
        {
            throw new ArgumentException("Hạn xử lý mới phải sau lúc mở lại.", nameof(newDueUtc));
        }

        MoveTo(TicketStatus.InProgress, actorId, reason, nowUtc);
        ReopenCount++;
        DueAtUtc = newDueUtc;
        IsOverdue = false;
        OverdueAtUtc = null;
        ResolvedAtUtc = null;
    }

    public void Reject(string reason, Guid actorId, DateTime nowUtc)
    {
        RequireReason(reason, "lý do từ chối");
        MoveTo(TicketStatus.Rejected, actorId, reason, nowUtc);
    }

    public void Cancel(Guid actorId, DateTime nowUtc)
    {
        MoveTo(TicketStatus.Cancelled, actorId, null, nowUtc);
    }

    public void ChangePriority(Priority newPriority, DateTime newDueUtc, Guid actorId, DateTime nowUtc)
    {
        if (!IsOpen)
        {
            throw new InvalidOperationException("Chỉ có thể đổi ưu tiên của phiếu đang mở.");
        }

        if (!Enum.IsDefined(newPriority))
        {
            throw new ArgumentOutOfRangeException(nameof(newPriority));
        }

        if (newDueUtc <= nowUtc)
        {
            throw new ArgumentException("Hạn xử lý mới phải sau thời điểm hiện tại.", nameof(newDueUtc));
        }

        Priority = newPriority;
        DueAtUtc = newDueUtc;
    }

    public bool MarkOverdue(DateTime nowUtc)
    {
        if (!IsOpen || IsOverdue || nowUtc <= DueAtUtc)
        {
            return false;
        }

        IsOverdue = true;
        OverdueAtUtc = nowUtc;
        return true;
    }

    private void MoveTo(TicketStatus to, Guid actorId, string? note, DateTime nowUtc)
    {
        if (!Allowed[Status].Contains(to))
        {
            throw new InvalidOperationException($"Không thể chuyển phiếu từ {Status} sang {to}.");
        }

        _history.Add(TicketHistory.Create(Id, Status, to, actorId, note, nowUtc));
        Status = to;
    }

    private static void RequireReason(string? text, string what)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 1000)
        {
            throw new ArgumentException($"Cần nhập {what} (tối đa 1000 ký tự).", nameof(text));
        }
    }
}
