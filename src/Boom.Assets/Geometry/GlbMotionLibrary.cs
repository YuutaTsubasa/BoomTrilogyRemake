using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Boom.Remake.Assets;

internal static class GlbMotionLibrary
{
    private readonly record struct Channel(uint Joint, string Path, int Count, ReadOnlyMemory<byte> Times, ReadOnlyMemory<byte> Values)
    {
        private int Width => Values.Length / (Times.Length / FLOAT_BYTES);

        public KeyTrack Decode(float rate, int duration)
        {
            var timeKeys = MemoryMarshal.Cast<byte, float>(Times.Span);
            if (timeKeys.Length > Count && (timeKeys[Count] != duration / rate || timeKeys[Count] <= timeKeys[Count - ONE]
                || !Values.Span[^Width..].SequenceEqual(Values.Span.Slice((Count - ONE) * Width, Width))))
                throw new InvalidDataException("Invalid final Wii U animation hold.");

            var times = Times;
            var previous = BEFORE_FIRST;
            var frames = Enumerable.Range(FIRST, Count).Select(index =>
            {
                var time = MemoryMarshal.Cast<byte, float>(times.Span)[index];
                var frame = MathF.Round(time * rate);
                if (!float.IsFinite(frame) || frame <= previous || frame > duration || frame / rate != time)
                    throw new InvalidDataException("Invalid Wii U animation key time.");

                previous = frame;
                return frame;
            }).ToArray();

            var values = Path == ROTATION ? MemoryMarshal.Cast<byte, Vector4>(Values.Span)[..Count].ToArray()
                : Array.ConvertAll(MemoryMarshal.Cast<byte, Vector3>(Values.Span)[..Count].ToArray(), v => new Vector4(v, VECTOR_W));
            if (values.Any(v => !float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z) || !float.IsFinite(v.W)))
                throw new InvalidDataException("Nonfinite Wii U animation value.");

            return new(frames, values);
        }
    }

    private const string ANIMATIONS = "animations", EXTRAS = "extras", LIBRARY = "boomMotionLibrary", CLIP = "boomClip";
    private const string PATH = "path", RATE = "rate", START = "start", END = "end", NAME = "name", JOINTS = "joints";
    private const string CHANNELS = "channels", SAMPLERS = "samplers", SAMPLER = "sampler", TARGET = "target", NODE = "node";
    private const string INPUT = "input", OUTPUT = "output", KEYS = "boomKeys", INTERPOLATION = "interpolation", LINEAR = "LINEAR";
    private const string SCALAR = "SCALAR", VEC3 = "VEC3", VEC4 = "VEC4", ROTATION = "rotation", TRANSLATION = "translation", SCALE = "scale";
    private const int FLOAT_BYTES = sizeof(float);
    private const int FIRST = 0, VERSION = 1, ONE = 1;
    private const float BEFORE_FIRST = -1f, VECTOR_W = 0f;

    public static CryClip[]? Read(GlbData data, JsonElement bodyExtras, JsonElement skin, Bone[] bones)
    {
        if (!bodyExtras.TryGetProperty(LIBRARY, out var marker))
            return null;

        if (marker.GetInt32() != VERSION)
            throw new InvalidDataException("Unknown Wii U animation library version.");

        var jointIds = skin.GetProperty(JOINTS).Items().Select((node, index) => (Node: node.GetInt32(), bones[index].Id))
            .ToDictionary(j => j.Node, j => j.Id);
        return data.Root.GetProperty(ANIMATIONS).Items().Select(animation => _Clip(data, animation, jointIds)).ToArray();
    }

    private static CryClip _Clip(GlbData data, JsonElement animation, Dictionary<int, uint> jointIds)
    {
        var clip = animation.GetProperty(EXTRAS).GetProperty(CLIP);
        var path = clip.GetProperty(PATH).GetString() ?? throw new InvalidDataException("Missing clip path.");
        var rate = clip.GetProperty(RATE).GetSingle();
        var start = clip.GetProperty(START).GetInt32();
        var end = clip.GetProperty(END).GetInt32();
        var duration = checked(end - start);
        if (!float.IsFinite(rate) || rate <= VECTOR_W || duration < FIRST || System.IO.Path.GetFileNameWithoutExtension(path) != animation.GetProperty(NAME).GetString())
            throw new InvalidDataException("Invalid Wii U clip metadata.");

        var samplers = animation.GetProperty(SAMPLERS).Items();
        var channels = animation.GetProperty(CHANNELS).Items().Select(c => _Channel(data, samplers, c, jointIds)).ToArray();
        return new CryClip(path, rate, start, end, new(() => new(FIRST, duration, channels.GroupBy(c => c.Joint)
            .ToDictionary(g => g.Key, g => _Tracks(g, rate, duration)))));
    }

    private static Channel _Channel(GlbData data, JsonElement[] samplers, JsonElement c, Dictionary<int, uint> jointIds)
    {
        var target = c.GetProperty(TARGET);
        var property = target.GetProperty(PATH).GetString();
        var sampler = samplers[c.GetProperty(SAMPLER).GetInt32()];
        if (property is not (TRANSLATION or ROTATION or SCALE) || sampler.GetProperty(INTERPOLATION).GetString() != LINEAR)
            throw new InvalidDataException("Unsupported Wii U animation channel.");

        var input = sampler.GetProperty(INPUT);
        var output = sampler.GetProperty(OUTPUT).GetInt32();
        var count = data.Count(input);
        var keys = sampler.TryGetProperty(EXTRAS, out var extra) && extra.TryGetProperty(KEYS, out var keyCount) ? keyCount.GetInt32() : count;
        if (keys < ONE || keys > count || count - keys > ONE)
            throw new InvalidDataException("Invalid Wii U animation key count.");

        var times = data.PackedBytes<float>(input.GetInt32(), SCALAR, GlbData.FLOAT, count);
        var values = property == ROTATION ? data.PackedBytes<Vector4>(output, VEC4, GlbData.FLOAT, count)
            : data.PackedBytes<Vector3>(output, VEC3, GlbData.FLOAT, count);
        return new Channel(jointIds[target.GetProperty(NODE).GetInt32()], property, keys, times, values);
    }

    private static JointTracks _Tracks(IEnumerable<Channel> channels, float rate, int duration)
    {
        var tracks = channels.ToDictionary(c => c.Path, c => c.Decode(rate, duration));
        KeyTrack? Track(string property) => tracks.TryGetValue(property, out var track) ? track : null;
        return new JointTracks(Track(TRANSLATION), Track(ROTATION), Track(SCALE));
    }
}
