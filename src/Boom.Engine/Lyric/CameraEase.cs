namespace Boom.Remake.Engine.Lyric;

public readonly record struct CameraFollow(float Value, float Speed);

public readonly record struct CameraEase(float Push, float Drag, float TopSpeed, float Gain)
{
    private const float STOPPED = 0f, WHOLE = 1f;

    public CameraFollow Toward(CameraFollow state, float goal, float seconds)
    {
        var left = goal - state.Value;
        var along = MathF.Max(STOPPED, state.Speed * MathF.Sign(left));
        var pushed = along + (Push - Drag * along) * seconds;
        var settling = MathF.Abs(left) * Gain / (WHOLE + Gain * seconds);
        var speed = MathF.CopySign(MathF.Min(MathF.Min(pushed, TopSpeed), settling), left);
        return new(state.Value + speed * seconds, speed);
    }
}
