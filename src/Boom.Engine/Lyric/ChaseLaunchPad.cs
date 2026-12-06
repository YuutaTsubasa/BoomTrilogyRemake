using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Engine.Lyric;

public sealed class ChaseLaunchPad : ChaseTrigger
{
    private const float REST = 0;
    public Vector3 Target { get; }
    public float Speed { get; }
    public float Duration { get; }

    public ChaseLaunchPad(Vector3 position, Vector3 axisX, Vector3 axisY, Vector3 axisZ, Vector3 min, Vector3 max,
        Vector3 target, float speed, float duration) : base(position, axisX, axisY, axisZ, min, max)
    {
        if (!Finite(target) || !float.IsFinite(speed) || speed <= REST || !float.IsFinite(duration) || duration < REST)
            throw new InvalidDataException("Invalid chase launch target or flight speed.");

        Target = target;
        Speed = speed;
        Duration = duration;
    }

    public ChaseFlight? Launch(Vector3 feet) => Contains(feet) ? new(feet, Target, Speed, Duration) : null;

    public static ChaseLaunchPad Read(Stream stream) => JsonSerializer.Deserialize(stream, LyricJsonContext.CONFIGURED.ChaseLaunchPad)
        ?? throw new InvalidDataException("Expected a chase launch pad.");

    public void Write(Stream stream) => JsonSerializer.Serialize(stream, this, LyricJsonContext.CONFIGURED.ChaseLaunchPad);
}
