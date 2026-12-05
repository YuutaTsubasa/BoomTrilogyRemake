using System.Buffers.Binary;
using System.Text;

namespace Boom.Remake.Assets;

public enum PcmEventMode { Once, Repeat }
public readonly record struct FevSoundEvent(string Bank, string Sample, PcmEventMode Mode);

public sealed class FevEventProject
{
    private readonly record struct Instance(int Definition, ushort Mode, int LoopCount);
    private readonly record struct GroupReader(FevSection Legacy, string[] Keys, HashSet<string> Categories, bool MusicOnly);
    private const int FIRST = 0, EMPTY = 0, SINGLE_BANK = 1, SINGLE_WAVE = 1, NO_GROUP_PROPERTIES = 0;
    private const byte TERMINATOR = 0;
    private const int WORD = sizeof(int), RIFF_PREFIX = 8, CHUNK_TAG = 4, VERSION = 0x00450000;
    private const int PROJECT_SIZES = 8, BANK_SETTINGS = 20, CATEGORY_SETTINGS = 16, GROUP_HEADER = 16;
    private const int SIMPLE = 16, LAYERED = 8, COMMON_HEADER = 168, SIMPLE_BODY = 66, NAME_INDEX = 4;
    private const int DEFINITION_INDEX = 4, LOOP_MODE = 18, LOOP_COUNT = 22, INDEFINITE = -1;
    private const ushort LOOP_UNTIL_STOP = 0, ONE_SHOT = 1;
    private const int MIXER_BYTES = 74, DEFINITION_HEADER = 12, DEFINITION_SETTINGS = 8, WAVE_TRAILER = 12;
    private const int SILENCE = 2, WAVE = 0, WAVE_SETTINGS = 4;
    private const string FMT = "FMT ", LIST = "LIST", LGCY = "LGCY", STRR = "STRR", CATEGORY = "music";
    private const char SLASH = '/', BACKSLASH = '\\';
    private static readonly byte[] RIFF = "RIFF"u8.ToArray(), TYPE = "FEV "u8.ToArray(), PROJECT = "PROJ"u8.ToArray();
    private readonly Dictionary<string, Instance?> _events = new(StringComparer.OrdinalIgnoreCase);
    private readonly string?[] _definitions;
    public string Bank { get; }

    public FevEventProject(ReadOnlyMemory<byte> file) : this(file, musicOnly: false) { }

    internal FevEventProject(ReadOnlyMemory<byte> file, bool musicOnly)
    {
        var chunks = _Project(file).Chunks();
        var keys = _Strings(_Section(chunks, STRR));
        var legacy = _Section(chunks, LGCY);
        legacy.Take(PROJECT_SIZES);
        legacy.Name();
        if (legacy.Word() != SINGLE_BANK || legacy.Word() != SINGLE_BANK)
            throw new InvalidDataException("Expected a single FEV wave bank.");

        legacy.Take(BANK_SETTINGS);
        Bank = legacy.Name();
        if (!RecipePath.IsFileName(Bank))
            throw new InvalidDataException("Invalid FEV wave bank name.");

        var reader = new GroupReader(legacy, keys, _Categories(legacy), musicOnly);
        var roots = legacy.Count(GROUP_HEADER);
        Array.ForEach(Enumerable.Range(FIRST, roots).ToArray(), _ => _ReadGroup(reader, root: true));
        var mixers = legacy.Count(MIXER_BYTES);
        legacy.Take(mixers * MIXER_BYTES);
        _definitions = Enumerable.Range(FIRST, legacy.Count(DEFINITION_HEADER)).Select(_ => _ReadDefinition(legacy)).ToArray();
        if (_events.Values.Any(item => item is {} instance && instance.Definition >= _definitions.Length))
            throw new InvalidDataException("FEV event references an unknown sound definition.");
    }

    private static FevSection _Project(ReadOnlyMemory<byte> file)
    {
        var riff = new FevSection(file);
        if (!riff.Take(CHUNK_TAG).Span.SequenceEqual(RIFF) || riff.Word() != file.Length - RIFF_PREFIX || !riff.Take(CHUNK_TAG).Span.SequenceEqual(TYPE))
            throw new InvalidDataException("Expected an FMOD RIFF FEV project.");

        var top = riff.Chunks();
        var list = _Section(top, LIST);
        if (_Section(top, FMT).Word() != VERSION || !list.Take(CHUNK_TAG).Span.SequenceEqual(PROJECT))
            throw new InvalidDataException("Unsupported FMOD project format.");

        return list;
    }

    private static HashSet<string> _Categories(FevSection legacy)
    {
        var knownCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { legacy.Name() };
        legacy.Take(CATEGORY_SETTINGS);
        var categories = legacy.Count(WORD + CATEGORY_SETTINGS + WORD);
        Array.ForEach(Enumerable.Range(FIRST, categories).ToArray(), _ =>
        {
            knownCategories.Add(legacy.Name());
            legacy.Take(CATEGORY_SETTINGS);
            if (legacy.Word() != EMPTY)
                throw new InvalidDataException("Unsupported nested FEV category.");
        });
        return knownCategories;
    }

    private void _ReadGroup(GroupReader reader, bool root)
    {
        var legacy = reader.Legacy;
        _Key(reader.Keys, legacy.Word());
        var properties = legacy.Word();
        var children = legacy.Count(GROUP_HEADER);
        var events = legacy.Count(COMMON_HEADER + WORD);
        if (properties != NO_GROUP_PROPERTIES || children != EMPTY && (!root || events != EMPTY))
            throw new InvalidDataException("Unsupported FEV group layout.");

        Array.ForEach(Enumerable.Range(FIRST, children).ToArray(), _ => _ReadGroup(reader, root: false));
        Array.ForEach(Enumerable.Range(FIRST, events).ToArray(), _ => _ReadEvent(reader));
    }

    private void _ReadEvent(GroupReader reader)
    {
        var legacy = reader.Legacy;
        var header = legacy.Take(COMMON_HEADER).Span;
        var name = _Key(reader.Keys, BinaryPrimitives.ReadInt32LittleEndian(header[NAME_INDEX..]));
        var type = BinaryPrimitives.ReadInt32LittleEndian(header);
        var instance = type switch
        {
            SIMPLE => _Simple(legacy), LAYERED when !reader.MusicOnly => _SkipLayered(legacy),
            _ => throw new InvalidDataException($"Unsupported FEV event type for {name}.")
        };
        var category = legacy.Name();
        if (!reader.Categories.Contains(category) || reader.MusicOnly && !category.Equals(CATEGORY, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Unsupported FEV category {category} for {name}.");

        if (!_events.TryAdd(name, instance))
            throw new InvalidDataException($"Duplicate FEV event {name}.");
    }

    private static string _Key(string[] keys, int index) =>
        index >= FIRST && index < keys.Length ? keys[index] : throw new InvalidDataException("Invalid FEV name reference.");

    private static string? _ReadDefinition(FevSection legacy)
    {
        legacy.Take(DEFINITION_SETTINGS);
        var count = legacy.Word();
        if (count == EMPTY)
            return null;

        if (count != SINGLE_WAVE)
            throw new InvalidDataException("Unsupported multi-wave FEV definition.");

        var type = legacy.Word();
        legacy.Take(WAVE_SETTINGS);
        if (type == SILENCE)
            return null;

        if (type != WAVE)
            throw new InvalidDataException("Unsupported FEV wave source.");

        var path = legacy.Name();
        legacy.Take(WAVE_TRAILER);
        return Path.GetFileNameWithoutExtension(path.Replace(BACKSLASH, SLASH));
    }

    internal string Sample(string name) => _events.TryGetValue(name, out var item) && item is {} sound && _definitions[sound.Definition] is { Length: > EMPTY } sample
        ? sample : throw new InvalidDataException($"Missing single FEV sample for event {name}.");

    public FevSoundEvent Read(string name)
    {
        var sample = Sample(name);
        var sound = _events[name]!.Value;
        var mode = (sound.Mode, sound.LoopCount) switch
        {
            (ONE_SHOT, INDEFINITE) => PcmEventMode.Once,
            (LOOP_UNTIL_STOP, INDEFINITE) => PcmEventMode.Repeat,
            _ => throw new InvalidDataException($"Unsupported FEV loop mode {sound.Mode} or count {sound.LoopCount} for {name}.")
        };
        return new(Bank, sample, mode);
    }

    private static Instance _Simple(FevSection section)
    {
        var data = section.Take(SIMPLE_BODY).Span;
        return new(BinaryPrimitives.ReadUInt16LittleEndian(data[DEFINITION_INDEX..]),
            BinaryPrimitives.ReadUInt16LittleEndian(data[LOOP_MODE..]), BinaryPrimitives.ReadInt32LittleEndian(data[LOOP_COUNT..]));
    }

    private static Instance? _SkipLayered(FevSection section)
    {
        const int LAYER_HEADER = 10, CLIPS = 6, ENVELOPES = 8, CLIP_BYTES = 58;
        var layers = section.Count(LAYER_HEADER);
        Array.ForEach(Enumerable.Range(FIRST, layers).ToArray(), _ =>
        {
            var layer = section.Take(LAYER_HEADER).Span;
            if (BinaryPrimitives.ReadUInt16LittleEndian(layer[ENVELOPES..]) != EMPTY)
                throw new InvalidDataException("Unsupported FEV layer envelope.");

            section.Take(BinaryPrimitives.ReadUInt16LittleEndian(layer[CLIPS..]) * CLIP_BYTES);
        });
        if (section.Word() != EMPTY || section.Word() != EMPTY)
            throw new InvalidDataException("Unsupported FEV layered parameter or user property.");

        section.Take(WORD);
        return null;
    }

    private static FevSection _Section(Dictionary<string, ReadOnlyMemory<byte>> chunks, string tag) => chunks.TryGetValue(tag, out var bytes)
        ? new(bytes) : throw new InvalidDataException($"Missing FEV chunk {tag}.");

    private static string[] _Strings(FevSection strings)
    {
        var offsets = Enumerable.Range(FIRST, strings.Count(WORD)).Select(_ => strings.Word()).ToArray();
        var table = strings.Take(strings.Remaining);
        return Array.ConvertAll(offsets, offset =>
        {
            if (offset < FIRST || offset >= table.Length)
                throw new InvalidDataException("FEV string points outside its table.");

            var bytes = table.Span[offset..];
            var end = bytes.IndexOf(TERMINATOR);
            return end >= FIRST ? Encoding.UTF8.GetString(bytes[..end]) : throw new InvalidDataException("Unterminated FEV table string.");
        });
    }
}
