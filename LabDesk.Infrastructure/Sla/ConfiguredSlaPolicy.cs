using LabDesk.Application.Tickets;
using LabDesk.Domain.Enums;
using Microsoft.Extensions.Options;

namespace LabDesk.Infrastructure.Sla;

public sealed class ConfiguredSlaPolicy(IOptions<SlaOptions> options) : ISlaPolicy
{
    private readonly SlaOptions _options = options.Value;

    public DateTime CalculateDueAt(Priority priority, DateTime fromUtc)
    {
        var hours = priority switch
        {
            Priority.Critical => _options.CriticalHours,
            Priority.High => _options.HighHours,
            Priority.Normal => _options.NormalHours,
            Priority.Low => _options.LowHours,
            _ => throw new ArgumentOutOfRangeException(nameof(priority), priority, "Unsupported ticket priority.")
        };

        return fromUtc.AddHours(hours);
    }
}
