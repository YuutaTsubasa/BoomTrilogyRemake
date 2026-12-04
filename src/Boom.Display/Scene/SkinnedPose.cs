using System.Numerics;
using Boom.Remake.Assets;

namespace Boom.Remake.Display.Scene;

public sealed class SkinnedPose
{
    private const int ROOT = 0, FIRST = 0;
    private readonly LyricHeroAsset _rig;
    private readonly Vector3[] _positions;
    private readonly Vector3[] _normals;
    private readonly Vector2[] _uv;
    private readonly Matrix4x4[] _world;
    private readonly Matrix4x4[] _skin;
    private readonly Dictionary<string, CryClip> _clips;

    public SkinnedPose(LyricHeroAsset rig)
    {
        _rig = rig;
        var first = rig.Parts.First();
        _positions = first.Vertices;
        _normals = first.Normals;
        _uv = first.Uv;
        _world = new Matrix4x4[rig.Bones.Length];
        _skin = new Matrix4x4[rig.Bones.Length];
        _clips = (rig.Clips ?? []).GroupBy(clip => Path.GetFileNameWithoutExtension(clip.Path), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
    }

    public bool Has(string clip) => _clips.ContainsKey(clip);

    public float Seconds(string clip) => _clips.TryGetValue(clip, out var found) ? found.Pose.Value.Frames / found.Rate : FIRST;

    public SceneVertex[] Pose(string clip, float seconds, bool loop = true)
    {
        if (_clips.TryGetValue(clip, out var found))
        {
            var pose = found.Pose.Value;
            var frame = seconds * found.Rate;
            frame = loop && pose.Frames > FIRST ? frame % pose.Frames : Math.Min(frame, pose.Frames);
            _Bones(pose, frame);
        }
        else
            _Bind();

        return _Skin();
    }

    private void _Bones(PoseClip clip, float frame) => Array.ForEach(Enumerable.Range(FIRST, _rig.Bones.Length).ToArray(), index =>
    {
        var bone = _rig.Bones[index];
        var local = clip.Tracks.TryGetValue(bone.Id, out var tracks) ? tracks.Sample(bone.LocalBind, frame, bone.Parent < ROOT) : bone.LocalBind;
        _world[index] = bone.Parent < ROOT ? local : local * _world[bone.Parent];
        _skin[index] = bone.InverseBind * _world[index];
    });

    private void _Bind() => Array.ForEach(Enumerable.Range(FIRST, _rig.Bones.Length).ToArray(), index => _skin[index] = Matrix4x4.Identity);

    private SceneVertex[] _Skin() => _rig.Vertices.Select((weights, i) =>
    {
        var transform = _skin[weights.A] * weights.Weights.X + _skin[weights.B] * weights.Weights.Y
            + _skin[weights.C] * weights.Weights.Z + _skin[weights.D] * weights.Weights.W;
        return new SceneVertex(Vector3.Transform(_positions[i], transform), Vector3.Normalize(Vector3.TransformNormal(_normals[i], transform)), _uv[i]);
    }).ToArray();
}
