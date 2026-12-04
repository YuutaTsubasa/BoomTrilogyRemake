using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct RoadControlPoint(Vector3 Position, Vector3 Incoming, Vector3 Outgoing, float BankDegrees);
