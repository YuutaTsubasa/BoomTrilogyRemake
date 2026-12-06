using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

[method: JsonConstructor]
public readonly record struct ChaseBoostPad(string Name, Vector3 Position, float Speed, float Seconds, float Acceleration)
{
    private const float NONE = 0;

    [JsonIgnore]
    public bool Valid => !string.IsNullOrWhiteSpace(Name) && float.IsFinite(Position.X) && float.IsFinite(Position.Y) && float.IsFinite(Position.Z)
        && float.IsFinite(Speed) && Speed > NONE && float.IsFinite(Seconds) && Seconds >= NONE && float.IsFinite(Acceleration) && Acceleration > NONE;
}
