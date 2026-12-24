using LabDesk.Application.Tickets;
using LabDesk.Domain.Enums;

namespace LabDesk.Tests.Support;

public sealed class TestSlaPolicy : ISlaPolicy
{
    public DateTime CalculateDueAt(Priority priority, DateTime fromUtc) => fromUtc.AddHours(priority switch
    {
        Priority.Critical => 4,
        Priority.High => 24,
        Priority.Normal => 72,
        Priority.Low => 168,
        _ => throw new ArgumentOutOfRangeException(nameof(priority))
    });
}
