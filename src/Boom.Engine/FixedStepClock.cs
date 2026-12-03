namespace Boom.Remake.Engine;

public sealed class FixedStepClock
{
    public const int HERTZ = 60;
    private const long MAX_FRAME_MILLISECONDS = 200;
    private const long MAX_FRAME_TICKS = MAX_FRAME_MILLISECONDS * TimeSpan.TicksPerMillisecond;
    private long _pendingUnits;

    public float Fraction => (float)Math.Min(_pendingUnits, TimeSpan.TicksPerSecond) / TimeSpan.TicksPerSecond;

    public void AddFrame(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        var elapsedTicks = Math.Min(elapsed.Ticks, MAX_FRAME_TICKS);
        _pendingUnits = checked(_pendingUnits + elapsedTicks * HERTZ);
    }

    public bool TryTakeStep()
    {
        if (_pendingUnits < TimeSpan.TicksPerSecond)
            return false;

        _pendingUnits -= TimeSpan.TicksPerSecond;
        return true;
    }
}
