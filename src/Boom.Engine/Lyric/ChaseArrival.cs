using System.Text.Json.Serialization;
using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

[method: JsonConstructor]
public readonly record struct ChaseArrival(string Hero, Vector3 Position, float Heading, int DelayTicks);
