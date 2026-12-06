namespace Boom.Remake.Assets;

public readonly record struct HandheldPlacedGeometry(HandheldGeometryInstance Instance, uint? MeshId);

public static class HandheldSceneLayout
{
    private const string GEOMETRY = "GEOB", INSTANCE = "GINS", INSTANCE_HEADER = "GINH";

    public static HandheldPlacedGeometry[] Read(ReadOnlyMemory<byte> assets, ReadOnlyMemory<byte> world)
    {
        var definitions = _ReadAssets(assets);
        return _ReadWorld(world).Where(instance => instance.Placed)
            .Select(instance => new HandheldPlacedGeometry(instance, _MeshId(definitions[instance.Definition], instance.Definition)))
            .ToArray();
    }

    private static ILookup<uint, HandheldGeometry> _ReadAssets(ReadOnlyMemory<byte> assets)
    {
        try
        {
            return new HandheldArchiveDirectory(assets).Assets().Where(region => region.Tag == GEOMETRY)
                .Select(region => HandheldGeometry.Read(_Slice(assets, region))).OfType<HandheldGeometry>()
                .ToLookup(definition => definition.Id);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException($"Invalid assets archive: {ex.Message}", ex);
        }
    }

    private static HandheldGeometryInstance[] _ReadWorld(ReadOnlyMemory<byte> world)
    {
        try
        {
            return new HandheldArchiveDirectory(world).World().Where(region => region.Tag == INSTANCE)
                .Select(region => _Instance(_Slice(world, region))).ToArray();
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException($"Invalid world archive: {ex.Message}", ex);
        }
    }

    private static HandheldCookedChunk _Slice(ReadOnlyMemory<byte> archive, HandheldChunkRegion region) =>
        new(region.Tag, archive.Slice((int)region.Offset, (int)region.Bytes));

    private static HandheldGeometryInstance _Instance(HandheldCookedChunk instance)
    {
        if (instance.Children().Where(chunk => chunk.Tag == INSTANCE_HEADER).ToArray() is not [var header])
            throw new InvalidDataException("Expected one geometry instance header.");

        return HandheldGeometryInstance.Read(header.Payload.Span);
    }

    private static uint? _MeshId(IEnumerable<HandheldGeometry> matches, uint id) => matches.ToArray() switch
    {
        [] => null,
        [var definition] => definition.Mesh,
        _ => throw new InvalidDataException($"Ambiguous handheld geometry definition {id}.")
    };
}
