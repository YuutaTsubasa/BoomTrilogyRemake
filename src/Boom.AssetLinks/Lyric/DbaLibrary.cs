using System.Text;

namespace Boom.Remake.Assets.Lyric;

public sealed partial class DbaLibrary
{
    private readonly record struct Track(int Count, int Format, int Offset);

    private const uint CONTROLLER = 0xcccc000d;
    private const int VERSION = 0x905, FIRST = 0, EMPTY = 0, SINGLE_CONTROLLER = 1, WORD = sizeof(int), HALF = sizeof(ushort);
    private const int POSITION_TIME = 4, POSITION_VALUE = 8, ROTATION_TIME = 12, ROTATION_VALUE = 16;
    private const float UNIT_FRAME = 1f;
    private const int COUNTS = 4 * WORD, TIME_FORMATS = 7, VALUE_FORMATS = 9, ALIGN = 4;
    private const int MOTION = 132, FRAME_TICKS = 8, TICK_SECONDS = 12, START_FRAME = 16, END_FRAME = 20, RECORD = 20;
    private readonly CryModelChunk _chunk;
    private readonly Track[] _times, _positions, _rotations;
    private readonly ReadOnlyMemory<byte> _storage;
    public CryClip[] Clips { get; }

    public DbaLibrary(ReadOnlyMemory<byte> bytes)
    {
        var controllers = CryModelChunks.Read(bytes).Values.Where(c => c.Type == CONTROLLER && c.Version == VERSION).ToArray();
        if (controllers.Length != SINGLE_CONTROLLER)
            throw new InvalidDataException("Expected a single Wii U animation controller version 0x905.");

        _chunk = controllers.Single();
        var at = FIRST;
        var positions = Count();
        var rotations = Count();
        var times = Count();
        var clips = Count();
        _times = Table(times, TIME_FORMATS);
        _positions = Table(positions, VALUE_FORMATS);
        _rotations = Table(rotations, VALUE_FORMATS);
        _times = Offsets(_times);
        _positions = Offsets(_positions);
        _rotations = Offsets(_rotations);
        var size = Count();
        Take((ALIGN - (at - COUNTS) % ALIGN) % ALIGN);
        _storage = _chunk.Data.Slice(Take(size), size);
        if (clips > (_chunk.Data.Length - at) / (MOTION + HALF + HALF + HALF))
            throw new InvalidDataException("Too many Wii U animation clips.");

        Clips = Enumerable.Range(FIRST, clips).Select(_ => Clip()).ToArray();

        int Take(int length)
        {
            if (length < EMPTY || length > _chunk.Data.Length - at)
                throw new InvalidDataException("Truncated Wii U animation database.");

            var start = at;
            at += length;
            return start;
        }

        int Count()
        {
            var value = _chunk.Int(Take(WORD));
            if (value < EMPTY)
                throw new InvalidDataException("Negative Wii U animation count.");

            return value;
        }

        Track[] Table(int count, int formats)
        {
            if (count > (_chunk.Data.Length - at) / HALF)
                throw new InvalidDataException("Truncated Wii U animation table.");

            var sizes = Enumerable.Range(FIRST, count).Select(_ => _chunk.UInt16(Take(HALF))).ToArray();
            var frequencies = Enumerable.Range(FIRST, formats).Select(_ => Count()).ToArray();
            if (frequencies.Sum(f => (long)f) != count)
                throw new InvalidDataException("Wii U animation format counts disagree.");

            return frequencies.SelectMany((amount, format) => Enumerable.Repeat(format, amount))
                .Select((format, index) => new Track(sizes[index], format, FIRST)).ToArray();
        }

        Track[] Offsets(Track[] tracks) => tracks.Select(t => t with { Offset = Count() }).ToArray();

        CryClip Clip()
        {
            var length = _chunk.UInt16(Take(HALF));
            var path = Encoding.UTF8.GetString(_chunk.Data.Span.Slice(Take(length), length));
            var motion = Take(MOTION);
            var rate = UNIT_FRAME / (_chunk.Int(motion + FRAME_TICKS) * _chunk.Float(motion + TICK_SECONDS));
            var start = _chunk.Int(motion + START_FRAME);
            var end = _chunk.Int(motion + END_FRAME);
            if (end < start || (long)end - start > int.MaxValue || !float.IsFinite(rate) || rate <= EMPTY)
                throw new InvalidDataException($"Invalid Wii U animation {path}.");

            Take(_chunk.UInt16(Take(HALF)));
            var count = _chunk.UInt16(Take(HALF));
            var first = Take(count * RECORD);
            return new(path, rate, start, end, new(() => _Decode(first, count, start, end)));
        }
    }

    private PoseClip _Decode(int first, int count, int start, int end)
    {
        var tracks = Enumerable.Range(FIRST, count).Aggregate(new Dictionary<uint, JointTracks>(), (result, i) =>
        {
            var at = first + i * RECORD;
            var joint = unchecked((uint)_chunk.Int(at));
            var translation = Keys(_chunk.Int(at + POSITION_TIME), _chunk.Int(at + POSITION_VALUE), _positions, false);
            var rotation = Keys(_chunk.Int(at + ROTATION_TIME), _chunk.Int(at + ROTATION_VALUE), _rotations, true);
            if (!result.TryAdd(joint, new(translation, rotation)))
                throw new InvalidDataException($"Duplicate joint in Wii U animation: {joint}.");

            return result;
        });
        return new(FIRST, end - start, tracks);

        KeyTrack? Keys(int timeIndex, int valueIndex, Track[] values, bool rotation)
        {
            if (valueIndex < FIRST || timeIndex < FIRST)
                return null;

            if (timeIndex >= _times.Length || valueIndex >= values.Length)
                throw new InvalidDataException("Invalid Wii U animation track reference.");

            var track = values[valueIndex];
            var frames = _Frames(_times[timeIndex]);
            if (frames.Length == EMPTY || frames.Length != track.Count)
                throw new InvalidDataException("Inconsistent Wii U animation key counts.");

            return new(frames.Select(f => (float)((long)f - start)).ToArray(), _Values(track, rotation));
        }
    }
}
