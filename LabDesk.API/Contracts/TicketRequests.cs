using System.ComponentModel.DataAnnotations;
using LabDesk.Domain.Enums;

namespace LabDesk.API.Contracts;

public sealed class CreateTicketRequest
{
    [Required]
    public Guid MachineId { get; init; }

    [EnumDataType(typeof(IssueCategory))]
    public IssueCategory Category { get; init; }

    [EnumDataType(typeof(Priority))]
    public Priority Priority { get; init; } = Priority.Normal;

    [Required]
    [StringLength(150, MinimumLength = 1)]
    [NoHtml]
    public string Title { get; init; } = string.Empty;

    [Required]
    [StringLength(4000, MinimumLength = 1)]
    [NoHtml]
    public string Description { get; init; } = string.Empty;
}

public sealed class ChangeTicketStatusRequest
{
    [EnumDataType(typeof(TicketStatus))]
    public TicketStatus Status { get; init; }

    [StringLength(1000)]
    [NoHtml]
    public string? Note { get; init; }

    public Guid? AssigneeId { get; init; }
}

public sealed class ChangeTicketPriorityRequest
{
    [EnumDataType(typeof(Priority))]
    public Priority Priority { get; init; }
}

public sealed class AddTicketCommentRequest
{
    [Required]
    [StringLength(1000, MinimumLength = 1)]
    [NoHtml]
    public string Content { get; init; } = string.Empty;
}
