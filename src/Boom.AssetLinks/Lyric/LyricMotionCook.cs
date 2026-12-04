using System.Numerics;
using System.Text.Json.Nodes;

namespace Boom.Remake.Assets.Lyric;

public static class LyricMotionCook
{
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
            var joints = skin.GetProperty(JOINTS).EnumerateArray().Select(n => n.GetInt32())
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

        Array.ForEach(joints.ToArray(), joint =>
        {
            if (!pose.Tracks.TryGetValue(joint.Key, out var tracks))
                return;

            Channel(joint.Value, ROTATION, tracks.Rotation);
            Channel(joint.Value, TRANSLATION, tracks.Translation);
            Channel(joint.Value, SCALE, tracks.Scale);
        });
        if (channels.Count == EMPTY)
            throw new InvalidDataException($"Empty Wii U animation {clip.Path}.");

        return new { name = Path.GetFileNameWithoutExtension(clip.Path), samplers, channels,
            extras = new { boomClip = new { path = clip.Path, rate = clip.Rate, start = clip.Start, end = clip.End } } };

        void Channel(int node, string path, KeyTrack? channel)
        {
            if (channel is not {} track)
                return;

            var frames = track.Frames;
            if (frames.First() < FIRST || frames.Last() > pose.Frames ||
                frames.Zip(frames.Skip(NEXT_KEY)).Any(pair => pair.Second <= pair.First))
                throw new InvalidDataException($"Invalid source key times in {clip.Path}.");

            var hold = frames.Last() < pose.Frames;
            var times = (hold ? frames.Append(pose.Frames) : frames).Select(f => f / clip.Rate).ToArray();
            if (times.Any(t => !float.IsFinite(t)) || track.Values.Any(v =>
                !float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z) || !float.IsFinite(v.W)))
                throw new InvalidDataException($"Nonfinite Wii U animation in {clip.Path}.");

            var input = writer.Append(times, SCALAR, times.First(), times.Last());
            var values = hold ? [..track.Values, track.Values.Last()] : track.Values;
            var output = path == ROTATION ? writer.Append(values, VEC4) :
                writer.Append(Array.ConvertAll(values, v => new Vector3(v.X, v.Y, v.Z)), VEC3);
            var sampler = samplers.Count;
            var metadata = new Dictionary<string, object> { [INPUT] = input, [OUTPUT] = output, [INTERPOLATION] = LINEAR };
            if (hold)
                metadata.Add(EXTRAS, new Dictionary<string, int> { [KEYS] = frames.Length });
            samplers.Add(metadata);
            channels.Add(new { sampler, target = new { node, path } });
        }
    }
}
