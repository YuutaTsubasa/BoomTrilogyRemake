namespace Boom.Remake.Engine;

public sealed class CheckpointDropTiming
{
    private const int ONE = 1;
    private const float ZERO = 0f;
    private readonly float _framesPerTick, _clipFrames;

    public int BlackTicks { get; }
    public int ActorStart { get; }
    public int FadeStart { get; }
    public int FadeTicks { get; }
    public int Duration { get; }

    public CheckpointDropTiming(int blackTicks, int revealDelay, int fadeDelay, int fadeTicks, float clipFrames, float framesPerTick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(blackTicks);
        ArgumentOutOfRangeException.ThrowIfNegative(revealDelay);
        ArgumentOutOfRangeException.ThrowIfNegative(fadeDelay);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fadeTicks);
        if (!float.IsFinite(clipFrames) || clipFrames <= ZERO)
            throw new ArgumentOutOfRangeException(nameof(clipFrames));

        if (!float.IsFinite(framesPerTick) || framesPerTick <= ZERO)
            throw new ArgumentOutOfRangeException(nameof(framesPerTick));

        (_clipFrames, _framesPerTick, BlackTicks, FadeTicks) = (clipFrames, framesPerTick, blackTicks, fadeTicks);
        checked
        {
            ActorStart = blackTicks + revealDelay;
            FadeStart = ActorStart + fadeDelay;
            Duration = Math.Max(FadeStart + FadeTicks, ActorStart + (int)Math.Ceiling((double)clipFrames / framesPerTick));
        }
    }

    public int? Next(int elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(elapsed);
        return elapsed >= Duration - ONE ? null : elapsed + ONE;
    }

    public float ActorFrame(int elapsed) => (float)Math.Clamp(((double)elapsed - ActorStart) * _framesPerTick, ZERO, _clipFrames);

    public float MatteOpacity(int elapsed) => Math.Clamp((float)(((double)FadeStart + FadeTicks - elapsed) / FadeTicks), ZERO, ONE);
}
