namespace Boom.Remake.Engine;

public sealed class FixedStepClock
{
    public const int STEPS_PER_SECOND = 60;
    private const long MAX_FRAME_MILLISECONDS = 200;
    private const long NO_PENDING_TIME = 0;
    private const long MAX_FRAME_TICKS = MAX_FRAME_MILLISECONDS * TimeSpan.TicksPerMillisecond;
    private long _pendingUnits;

    public float Fraction => (float)Math.Min(_pendingUnits, TimeSpan.TicksPerSecond) / TimeSpan.TicksPerSecond;

    public void AddFrame(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        var elapsedTicks = Math.Min(elapsed.Ticks, MAX_FRAME_TICKS);
        _pendingUnits = checked(_pendingUnits + elapsedTicks * STEPS_PER_SECOND);
    }

    public void Reset() => _pendingUnits = NO_PENDING_TIME;

    public bool TryTakeStep()
    {
        if (_pendingUnits < TimeSpan.TicksPerSecond)
            return false;

        _pendingUnits -= TimeSpan.TicksPerSecond;
        return true;
    }
}
