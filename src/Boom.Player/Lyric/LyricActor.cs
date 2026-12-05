using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display.Scene;

namespace Boom.Remake.Player.Lyric;

public sealed class LyricActor
{
    private const int FIRST = 0, ONE_STREAM = 1;
    private readonly LyricSkinnedPose _pose;
    private readonly Vector2[] _uv;
    public int[] Models { get; }

    public LyricActor(LyricHeroAsset rig, SceneGeometry geometry, int copies)
    {
        _pose = new LyricSkinnedPose(rig);
        var skinned = rig.Parts.Where(part => part.Vertices.Length == rig.Vertices.Length).ToArray();
        if (skinned.Select(part => (part.Vertices, part.Normals, part.Uv)).Distinct().Count() != ONE_STREAM)
            throw new InvalidDataException("A skinned actor's parts must share one vertex stream.");

        _uv = skinned[FIRST].Uv;
        Models = Enumerable.Range(FIRST, copies).Select(_ => geometry.Add(_Copy(skinned))).ToArray();
    }

    public SceneVertex[] Vertices(string clip, float seconds)
    {
        var mesh = _pose.Pose(clip, seconds);
        return mesh.Positions.Select((position, i) => new SceneVertex(position, mesh.Normals[i], _uv[i])).ToArray();
    }

    private static CryPart[] _Copy(CryPart[] parts)
    {
        var first = parts[FIRST];
        var vertices = (Vector3[])first.Vertices.Clone();
        var normals = (Vector3[])first.Normals.Clone();
        var uv = (Vector2[])first.Uv.Clone();
        return Array.ConvertAll(parts, part => part with { Vertices = vertices, Normals = normals, Uv = uv });
    }
}
