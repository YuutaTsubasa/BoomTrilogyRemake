using System.Numerics;
using System.Text.Json.Nodes;

namespace Boom.Remake.Assets.Lyric;

public static class LyricMotionCook
{
    private readonly record struct Motion(CryClip Clip, PoseClip Pose, List<object> Samplers, List<object> Channels);
    private const int EMPTY = 0, FIRST = 0, NEXT_KEY = 1, VERSION = 1;
    private const string NODES = "nodes", SKIN = "skin", SKINS = "skins", JOINTS = "joints", ID = "jointId";
    private const string EXTRAS = "extras", RIG = "boomHeroRig", LIBRARY = "boomMotionLibrary", ANIMATIONS = "animations";
    private const string ROTATION = "rotation", TRANSLATION = "translation", SCALE = "scale", LINEAR = "LINEAR";
    private const string INPUT = "input", OUTPUT = "output", INTERPOLATION = "interpolation", KEYS = "boomKeys";
    private const string SCALAR = "SCALAR", VEC3 = "VEC3", VEC4 = "VEC4", RIG_INPUT = "Wii U bind rig", NAME = "name";

    public static void Write(Stream output, ReadOnlyMemory<byte> rig, ReadOnlyMemory<byte> database, string? expectedHero = null)
    {
        var library = new DbaLibrary(database);
        if (library.Clips.Length == EMPTY)
            throw new InvalidDataException("Empty Wii U animation library.");

        GlbData.Open(RIG_INPUT, rig, data =>
        {
            var root = JsonObject.Create(data.Root) ?? throw new InvalidDataException("Missing rig document.");
            var nodes = data.Root.GetProperty(NODES);
            var bodyIndex = Enumerable.Range(FIRST, nodes.GetArrayLength()).Single(i =>
                nodes[i].TryGetProperty(EXTRAS, out var extras) && extras.TryGetProperty(RIG, out var marker) && marker.GetInt32() == VERSION);
            var body = nodes[bodyIndex];
            if (expectedHero != null && !string.Equals(body.GetProperty(NAME).GetString(), expectedHero, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Bind rig does not match selected Wii U hero {expectedHero}.");

            if (body.GetProperty(EXTRAS).TryGetProperty(LIBRARY, out _) ||
                data.Root.TryGetProperty(ANIMATIONS, out var animations) && animations.GetArrayLength() > EMPTY)
                throw new InvalidDataException("Expected a bind rig without an animation library.");

            var skin = data.Root.GetProperty(SKINS)[body.GetProperty(SKIN).GetInt32()];
            var joints = skin.GetProperty(JOINTS).Items().Select(n => n.GetInt32())
                .ToDictionary(index => nodes[index].GetProperty(EXTRAS).GetProperty(ID).GetUInt32(), index => index);
            root[NODES]![bodyIndex]![EXTRAS]![LIBRARY] = VERSION;
            using var writer = new MotionGlbWriter(root, data.Binary);
            var motions = library.Clips.Select(clip => _Animation(clip, joints, writer)).ToArray();
            writer.Write(output, motions);
            return true;
        });
    }

    private static object _Animation(CryClip clip, Dictionary<uint, int> joints, MotionGlbWriter writer)
    {
        var pose = clip.Pose.Value;
        var samplers = new List<object>();
        var channels = new List<object>();
        if (pose.Tracks.Keys.Except(joints.Keys).Any())
            throw new InvalidDataException($"Unbound Wii U animation joints in {clip.Path}.");

        var motion = new Motion(clip, pose, samplers, channels);
        Array.ForEach(joints.ToArray(), joint =>
        {
            if (!pose.Tracks.TryGetValue(joint.Key, out var tracks))
                return;

            _Channel(motion, writer, joint.Value, ROTATION, tracks.Rotation);
            _Channel(motion, writer, joint.Value, TRANSLATION, tracks.Translation);
            _Channel(motion, writer, joint.Value, SCALE, tracks.Scale);
        });
        if (channels.Count == EMPTY)
            throw new InvalidDataException($"Empty Wii U animation {clip.Path}.");

        return new { name = Path.GetFileNameWithoutExtension(clip.Path), samplers, channels,
            extras = new { boomClip = new { path = clip.Path, rate = clip.Rate, start = clip.Start, end = clip.End } } };
    }

    private static void _Channel(Motion motion, MotionGlbWriter writer, int node, string path, KeyTrack? channel)
    {
        if (channel is not {} track)
            return;

        var frames = track.Frames;
        if (frames.First() < FIRST || frames.Last() > motion.Pose.Frames ||
            frames.Zip(frames.Skip(NEXT_KEY)).Any(pair => pair.Second <= pair.First))
            throw new InvalidDataException($"Invalid source key times in {motion.Clip.Path}.");

        var hold = frames.Last() < motion.Pose.Frames;
        var times = (hold ? frames.Append(motion.Pose.Frames) : frames).Select(f => f / motion.Clip.Rate).ToArray();
        if (times.Any(t => !float.IsFinite(t)) || track.Values.Any(v =>
            !float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z) || !float.IsFinite(v.W)))
            throw new InvalidDataException($"Nonfinite Wii U animation in {motion.Clip.Path}.");

        var input = writer.Append(times, SCALAR, times.First(), times.Last());
        var values = hold ? [..track.Values, track.Values.Last()] : track.Values;
        var output = path == ROTATION ? writer.Append(values, VEC4) :
            writer.Append(Array.ConvertAll(values, v => new Vector3(v.X, v.Y, v.Z)), VEC3);
        var sampler = motion.Samplers.Count;
        var metadata = new Dictionary<string, object> { [INPUT] = input, [OUTPUT] = output, [INTERPOLATION] = LINEAR };
        if (hold)
            metadata.Add(EXTRAS, new Dictionary<string, int> { [KEYS] = frames.Length });
        motion.Samplers.Add(metadata);
        motion.Channels.Add(new { sampler, target = new { node, path } });
    }
}
