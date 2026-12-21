namespace LabDesk.Tests.Support;

public sealed class ManualClock : TimeProvider
{
    private readonly object _gate = new();
    private DateTimeOffset _utcNow;

    public ManualClock(DateTimeOffset initialUtcNow)
    {
        if (initialUtcNow.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Thời điểm phải có múi giờ UTC.", nameof(initialUtcNow));
        }

        _utcNow = initialUtcNow;
    }

    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _utcNow;
        }
    }

    public void SetUtcNow(DateTimeOffset utcNow)
    {
        if (utcNow.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Thời điểm phải có múi giờ UTC.", nameof(utcNow));
        }

        lock (_gate)
        {
            _utcNow = utcNow;
        }
    }

    public void Advance(TimeSpan amount)
    {
        if (amount < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Không thể lùi đồng hồ bằng Advance.");
        }

        lock (_gate)
        {
            _utcNow = _utcNow.Add(amount);
        }
    }
}
