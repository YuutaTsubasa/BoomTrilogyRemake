using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Engine.Lyric;

public sealed class ArenaTerrain : IArenaPlayerTerrain
{
    private readonly record struct Face(ArenaTriangle Shape, int Index);
    private sealed class Bounds
    {
        private const int LEAF_SIZE = 12, HALF = 2;
        private readonly Vector3 _min, _max;
        private readonly Bounds? _left, _right;
        private readonly Face[] _faces;

        public Bounds(Face[] faces)
        {
            _min = faces.Select(face => face.Shape.Min).Aggregate(Vector3.Min);
            _max = faces.Select(face => face.Shape.Max).Aggregate(Vector3.Max);
            if (faces.Length <= LEAF_SIZE)
            {
                _faces = faces;
                return;
            }

            _faces = [];
            var span = _max - _min;
            var sorted = faces.OrderBy(face => span.X > span.Y ? face.Shape.Min.X : face.Shape.Min.Y).ToArray();
            var middle = sorted.Length / HALF;
            _left = new(sorted[..middle]);
            _right = new(sorted[middle..]);
        }

        public IEnumerable<Face> Near(Vector3 feet, float floor = float.MinValue, float ceiling = float.MaxValue)
        {
            if (!_Inside(_min, _max, feet, floor, ceiling))
                return [];

            return _left == null ? _faces.Where(face => _Inside(face.Shape.Min, face.Shape.Max, feet, floor, ceiling))
                : _left.Near(feet, floor, ceiling).Concat(_right!.Near(feet, floor, ceiling));
        }

        private static bool _Inside(Vector3 min, Vector3 max, Vector3 feet, float floor, float ceiling) =>
            _Over(min, max, feet) && min.Z <= ceiling && max.Z >= floor;

        private static bool _Over(Vector3 min, Vector3 max, Vector3 feet) =>
            feet.X >= min.X && feet.X <= max.X && feet.Y >= min.Y && feet.Y <= max.Y;
    }

    private const float ENEMY_HEIGHT = 1.45f, ZERO = 0f;
    private readonly Bounds _bounds;
    private readonly ImmutableDictionary<int, ArenaLeash> _zones;
    public ImmutableArray<ArenaTriangle> Faces { get; }
    public ImmutableArray<ArenaLeash> Leashes { get; }

    public ArenaTerrain(ImmutableArray<ArenaTriangle> faces, ImmutableArray<ArenaLeash> leashes)
    {
        if (faces.IsDefaultOrEmpty || faces.Any(face => face == null) || leashes.IsDefault || leashes.Any(zone => zone == null)
            || leashes.DistinctBy(zone => zone.SpawnPoint).Count() != leashes.Length)
            throw new InvalidDataException("Invalid arena collision faces or leash assignments.");

        Faces = faces;
        Leashes = leashes;
        _bounds = new(faces.Select((face, index) => new Face(face, index)).ToArray());
        _zones = leashes.ToImmutableDictionary(zone => zone.SpawnPoint);
    }

    public Vector3 Slide(Vector3 start, Vector3 goal) => Slide(start, goal, ENEMY_HEIGHT);

    public Vector3 Slide(Vector3 start, Vector3 goal, float bodyHeight) =>
        start.X == goal.X && start.Y == goal.Y ? goal : _bounds.Near(goal).OrderBy(face => face.Index)
            .Aggregate(goal, (next, face) => face.Shape.Slide(start, next, bodyHeight));

    public float? Height(Vector3 feet, float minimum, float maximum) =>
        _bounds.Near(feet, minimum, maximum).Select(face => face.Shape.Elevation(feet, minimum, maximum, false)).Max();

    public float? Ceiling(Vector3 feet, float minimum, float maximum) =>
        _bounds.Near(feet, minimum, maximum).Select(face => face.Shape.Elevation(feet, minimum, maximum, true)).Min();

    public ClimbHold? ClimbableWall(Vector3 origin, Vector3 ray) => _bounds.Near(origin).Concat(_bounds.Near(origin + ray))
        .Where(face => face.Shape.Climbable && face.Shape.Wall).DistinctBy(face => face.Index)
        .Select(face => (face.Shape, distance: face.Shape.Hit(origin, ray))).Where(hit => hit.distance.HasValue).OrderBy(hit => hit.distance)
        .Select(hit => (ClimbHold?)new ClimbHold(origin + ray * hit.distance!.Value, Vector3.Dot(hit.Shape.Normal, ray) > ZERO ? -hit.Shape.Normal : hit.Shape.Normal))
        .FirstOrDefault();

    public Vector2 ChaseGoal(ArenaEnemyId enemy, Vector2 player) => _zones.TryGetValue(enemy.Point, out var leash) ? leash.Clamp(player) : player;

    public static ArenaTerrain Read(Stream input) => JsonSerializer.Deserialize<ArenaTerrain>(input, RoadDefinition.JSON)
        ?? throw new InvalidDataException("Missing arena terrain.");

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, RoadDefinition.JSON);
}
