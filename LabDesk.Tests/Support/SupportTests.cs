using LabDesk.Domain.Entities;

namespace LabDesk.Tests.Support;

public sealed class SupportTests
{
    [Fact]
    public void ManualClockAndFakeCurrentUser_ExposeConfiguredValues()
    {
        var now = new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);
        var clock = new ManualClock(now);
        var userId = Guid.NewGuid();
        var currentUser = new FakeCurrentUser { UserId = userId, Role = Roles.Technician };

        clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(now.AddMinutes(5), clock.GetUtcNow());
        Assert.Equal(userId, currentUser.UserId);
        Assert.Equal(Roles.Technician, currentUser.Role);
    }
}
