namespace LabDesk.Infrastructure.Sla;

public sealed class SlaOptions
{
    public const string SectionName = "Sla";

    public int CriticalHours { get; set; } = 4;
    public int HighHours { get; set; } = 24;
    public int NormalHours { get; set; } = 72;
    public int LowHours { get; set; } = 168;

    public bool IsValid => CriticalHours > 0 && HighHours > 0 && NormalHours > 0 && LowHours > 0;
}
