using System.Text.Json.Serialization;
namespace Boom.Remake.Engine.Lyric;

public readonly record struct ChaseInput(float Side, bool Jump);

[method: JsonConstructor]
public readonly record struct ChaseRide(string Road, float Distance, float Lane, float Lift, float LiftSpeed,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ChaseBoost? Boost = null);
