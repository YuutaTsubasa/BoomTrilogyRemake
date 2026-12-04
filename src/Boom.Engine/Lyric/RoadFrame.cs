using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct RoadFrame(Vector3 Position, Vector3 Forward, Vector3 Up)
{
    public Vector3 Right => Vector3.Cross(Forward, Up);
}
