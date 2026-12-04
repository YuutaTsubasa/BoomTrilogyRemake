namespace Boom.Remake.Engine;

public sealed class CheckpointDropTiming
{
    private const int NEXT_TICK = 1;
    private const float FIRST_FRAME = 0f, TRANSPARENT = 0f, OPAQUE = 1f;
    private readonly float _framesPerTick, _clipLengthInFrames;

    public int BlackTicks { get; }
    public int ActorStart { get; }
    public int FadeStart { get; }
    public int FadeTicks { get; }
    public int Duration { get; }

    public CheckpointDropTiming(int blackTicks, int revealDelay, int fadeDelay, int fadeTicks, float clipLengthInFrames, float framesPerTick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(blackTicks);
        ArgumentOutOfRangeException.ThrowIfNegative(revealDelay);
        ArgumentOutOfRangeException.ThrowIfNegative(fadeDelay);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fadeTicks);
        if (!float.IsFinite(clipLengthInFrames) || clipLengthInFrames <= FIRST_FRAME)
            throw new ArgumentOutOfRangeException(nameof(clipLengthInFrames));

        if (!float.IsFinite(framesPerTick) || framesPerTick <= FIRST_FRAME)
            throw new ArgumentOutOfRangeException(nameof(framesPerTick));

        (_clipLengthInFrames, _framesPerTick, BlackTicks, FadeTicks) = (clipLengthInFrames, framesPerTick, blackTicks, fadeTicks);
        checked
        {
            ActorStart = blackTicks + revealDelay;
            FadeStart = ActorStart + fadeDelay;
            Duration = Math.Max(FadeStart + FadeTicks, ActorStart + (int)Math.Ceiling((double)clipLengthInFrames / framesPerTick));
        }
    }

    public int? Next(int elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(elapsed);
        return elapsed >= Duration - NEXT_TICK ? null : elapsed + NEXT_TICK;
    }

    public float ActorTimeInFrames(int elapsed) => (float)Math.Clamp(((double)elapsed - ActorStart) * _framesPerTick, FIRST_FRAME, _clipLengthInFrames);

    public float MatteOpacity(int elapsed) => Math.Clamp((float)(((double)FadeStart + FadeTicks - elapsed) / FadeTicks), TRANSPARENT, OPAQUE);
}
