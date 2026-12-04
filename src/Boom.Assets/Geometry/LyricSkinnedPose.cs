using System.Numerics;

namespace Boom.Remake.Assets;

public readonly record struct SkinnedMesh(Vector3[] Positions, Vector3[] Normals);

public sealed class LyricSkinnedPose
{
    private const int ROOT = 0, FIRST = 0;
    private readonly LyricHeroAsset _rig;
    private readonly CryPart _mesh;
    private readonly Matrix4x4[] _world;
    private readonly Matrix4x4[] _skin;
    private readonly Dictionary<string, CryClip> _clips;

    public LyricSkinnedPose(LyricHeroAsset rig)
    {
        _rig = rig;
        _mesh = rig.Parts.FirstOrDefault(part => part.Vertices.Length == rig.Vertices.Length) is { Vertices: not null } mesh
            ? mesh : throw new InvalidDataException("The rig has no part that matches its skin weights.");
        _world = new Matrix4x4[rig.Bones.Length];
        _skin = new Matrix4x4[rig.Bones.Length];
        _clips = (rig.Clips ?? []).GroupBy(clip => Path.GetFileNameWithoutExtension(clip.Path), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
    }

    public bool Has(string clip) => _clips.ContainsKey(clip);

    public float Seconds(string clip) => _clips.TryGetValue(clip, out var found) ? found.Pose.Value.Frames / found.Rate : FIRST;

    public SkinnedMesh Pose(string clip, float seconds, bool loop = true)
    {
        if (_clips.TryGetValue(clip, out var found))
        {
            var pose = found.Pose.Value;
            var frame = Math.Max(FIRST, seconds * found.Rate);
            frame = loop && pose.Frames > FIRST ? frame % pose.Frames : Math.Min(frame, pose.Frames);
            _Bones(pose, frame);
        }
        else
            Array.Fill(_skin, Matrix4x4.Identity);

        var positions = _rig.Vertices.Select((weights, i) => weights.Apply(_mesh.Vertices[i], _skin)).ToArray();
        var normals = _rig.Vertices.Select((weights, i) => Vector3.Normalize(weights.ApplyNormal(_mesh.Normals[i], _skin))).ToArray();
        return new(positions, normals);
    }

    private void _Bones(PoseClip clip, float frame) => Array.ForEach(Enumerable.Range(FIRST, _rig.Bones.Length).ToArray(), index =>
    {
        var bone = _rig.Bones[index];
        var root = bone.Parent < ROOT;
        var local = clip.Tracks.TryGetValue(bone.Id, out var tracks) ? tracks.Sample(bone.LocalBind, frame, root) : bone.LocalBind;
        _world[index] = root ? local : local * _world[bone.Parent];
        _skin[index] = bone.InverseBind * _world[index];
    });
}
