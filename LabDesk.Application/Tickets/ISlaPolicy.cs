using LabDesk.Domain.Enums;

namespace LabDesk.Application.Tickets;

public interface ISlaPolicy
{
    DateTime CalculateDueAt(Priority priority, DateTime fromUtc);
}
