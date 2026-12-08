using System.Numerics;
using Boom.Remake.IO;

namespace Boom.Remake.Assets;

public readonly record struct StaticSceneLight(uint Mask, Vector3 Color, Vector3 Direction)
{
    public const uint NO_MASK = 0;

    public bool Matches(uint mask) => BitHelper.Overlaps(Mask, mask);
}

public static class HandheldSceneLights
{
    private const string LIGHT = "LITB", LIGHT_HEADER = "LITH", INSTANCE = "LINS", INSTANCE_HEADER = "LINH";

    public static StaticSceneLight[] Read(ReadOnlyMemory<byte> world)
    {
        var directory = new HandheldArchiveDirectory(world);
        var chunks = directory.World().ToLookup(chunk => chunk.Tag);
        var definitions = chunks[LIGHT].Select(chunk => directory.Child(chunk, LIGHT_HEADER))
            .Select(header => HandheldLightHeader.Read(_Payload(world, header))).ToLookup(light => light.Id);
        return chunks[INSTANCE].Select(chunk => directory.Child(chunk, INSTANCE_HEADER))
            .Select(header => _Light(_Payload(world, header), definitions)).OfType<StaticSceneLight>().ToArray();
    }

    private static StaticSceneLight? _Light(ReadOnlySpan<byte> data, ILookup<uint, HandheldLightHeader> definitions)
    {
        var mask = HandheldGeometryInstance.ReadLightMask(data);
        var instance = HandheldGeometryInstance.Read(data);
        if (!instance.Placed || mask == StaticSceneLight.NO_MASK)
            return null;

        if (definitions[instance.Definition].ToArray() is not [var light])
            throw new InvalidDataException($"Expected one light definition for ID {instance.Definition}.");

        var forward = HandheldGeometryInstance.ReadForward(data);
        return light.Sample(forward) is { } sample ? new(mask, sample.Color, sample.Direction) : null;
    }

    private static ReadOnlySpan<byte> _Payload(ReadOnlyMemory<byte> world, HandheldChunkRegion header) =>
        world.Span.Slice((int)header.Offset, (int)header.Bytes);
}
