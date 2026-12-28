using LabDesk.Domain.Enums;
using LabDesk.Infrastructure.Sla;
using Microsoft.Extensions.Options;

namespace LabDesk.Tests.Infrastructure;

public sealed class ConfiguredSlaPolicyTests
{
    private static readonly DateTime FromUtc = new(2026, 12, 27, 10, 30, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(Priority.Critical, 4)]
    [InlineData(Priority.High, 24)]
    [InlineData(Priority.Normal, 72)]
    [InlineData(Priority.Low, 168)]
    public void CalculateDueAt_AddsConfiguredHours(Priority priority, int hours)
    {
        var policy = new ConfiguredSlaPolicy(Options.Create(new SlaOptions()));

        var result = policy.CalculateDueAt(priority, FromUtc);

        Assert.Equal(FromUtc.AddHours(hours), result);
    }

    [Fact]
    public void CalculateDueAt_ThrowsForInvalidPriority()
    {
        var policy = new ConfiguredSlaPolicy(Options.Create(new SlaOptions()));

        Assert.Throws<ArgumentOutOfRangeException>(() => policy.CalculateDueAt((Priority)999, FromUtc));
    }
}
