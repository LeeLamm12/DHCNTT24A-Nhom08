namespace LabDesk.Infrastructure.Background;

public sealed class AutoCloseOptions
{
    public const string SectionName = "AutoClose";

    public int Days { get; set; } = 7;

    public bool IsValid => Days > 0;
}
