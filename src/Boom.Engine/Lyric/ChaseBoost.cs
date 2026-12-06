using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

[method: JsonConstructor]
public readonly record struct ChaseBoost(float Speed, float Target, float Seconds, float Acceleration)
{
    private const float NONE = 0;

    [JsonIgnore]
    public bool Valid => float.IsFinite(Speed) && Speed > NONE && float.IsFinite(Target) && Target > NONE
        && float.IsFinite(Seconds) && Seconds >= NONE && float.IsFinite(Acceleration) && Acceleration > NONE;
}
