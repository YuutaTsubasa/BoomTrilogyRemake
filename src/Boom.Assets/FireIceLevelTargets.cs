using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

public readonly record struct FireIceLevelTargets([property: JsonRequired] uint Rings, [property: JsonRequired] float Seconds)
{
    private const string LEVEL = "Level", NAME = "Name", PATH = "Path", ID = "Id";
    private const uint RING_TARGET = 1504644722, TIME_TARGET = 3747484206;
    private const int ZERO = 0;

    public static Dictionary<string, FireIceLevelTargets> Read(IEnumerable<HandheldScriptNode> records, IEnumerable<HandheldScriptNode> listing)
    {
        var kind = HandheldNameHash.Compute(LEVEL);
        var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Array.ForEach(listing.SelectMany(root => root.Descendants()).Where(row => row.Kind == kind).ToArray(), row =>
        {
            if (row.Attribute(NAME)?.Text is not {} name || row.Attribute(PATH)?.Text is not {} path
                || paths.TryGetValue(name, out var existing) && existing != path)
                throw new InvalidDataException("Missing or ambiguous stage path in the Fire & Ice level list.");

            paths[name] = path;
        });
        var result = new Dictionary<string, FireIceLevelTargets>(StringComparer.Ordinal);
        Array.ForEach(records.SelectMany(root => root.Children).Where(row => row.Kind == kind).ToArray(), row =>
        {
            if (row.Attribute(ID)?.Text is not {} name || !paths.TryGetValue(name, out var path))
                throw new InvalidDataException("Fire & Ice level record has no matching stage path.");

            var rings = row.Attributes.Where(a => a.Key == RING_TARGET).Select(a => a.ReadInt32()).DefaultIfEmpty(ZERO).First();
            var seconds = row.Attributes.Where(a => a.Key == TIME_TARGET).Select(a => a.ReadSingle()).DefaultIfEmpty(ZERO).First();
            if (rings < ZERO || !float.IsFinite(seconds) || seconds < ZERO || !result.TryAdd(path, new((uint)rings, seconds)))
                throw new InvalidDataException("Invalid or duplicate Fire & Ice level target.");
        });
        if (result.Count == ZERO)
            throw new InvalidDataException("Missing Fire & Ice level records.");

        return result;
    }
}
