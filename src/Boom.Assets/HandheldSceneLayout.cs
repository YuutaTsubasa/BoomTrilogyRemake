namespace Boom.Remake.Assets;

public readonly record struct HandheldPlacedGeometry(HandheldGeometryInstance Instance, uint? MeshId);

public static class HandheldSceneLayout
{
    private const int EMPTY = 0;
    private const string GEOMETRY = "GEOB", INSTANCE = "GINS", INSTANCE_HEADER = "GINH", MESH = "MESH";

    public static HandheldPlacedGeometry[] Read(ReadOnlyMemory<byte> assets, ReadOnlyMemory<byte> world)
    {
        var definitions = _ReadAssets(assets);
        return _ReadWorld(world).Where(instance => instance.Placed)
            .Select(instance => new HandheldPlacedGeometry(instance, _MeshId(definitions[instance.Definition], instance.Definition)))
            .ToArray();
    }

    public static Dictionary<uint, HandheldMesh> ReadMeshes(ReadOnlyMemory<byte> assets, IEnumerable<HandheldPlacedGeometry> placed)
    {
        var requested = placed.Select(instance => instance.MeshId).OfType<uint>().Distinct().ToArray();
        if (requested.Length == EMPTY)
            return [];

        var chunks = new HandheldArchiveDirectory(assets).Assets().Where(region => region.Tag == MESH)
            .Select(region => _Slice(assets, region)).ToLookup(HandheldMesh.ReadId);
        return requested.ToDictionary(id => id, id =>
        {
            if (chunks[id].ToArray() is not [var mesh])
                throw new InvalidDataException($"Expected one handheld mesh payload for ID {id}.");

            return HandheldMesh.Read(mesh);
        });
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
