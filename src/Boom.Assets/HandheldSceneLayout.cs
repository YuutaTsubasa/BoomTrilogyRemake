namespace Boom.Remake.Assets;

public readonly record struct HandheldPlacedGeometry(HandheldGeometryInstance Instance, uint? MeshId, uint LightMask = StaticSceneLight.NO_MASK);

public static class HandheldSceneLayout
{
    private readonly record struct Placement(HandheldGeometryInstance Instance, uint Mask);
    private const int EMPTY = 0;
    private const string GEOMETRY = "GEOB", INSTANCE = "GINS", INSTANCE_HEADER = "GINH", MESH = "MESH";

    public static HandheldPlacedGeometry[] Read(ReadOnlyMemory<byte> assets, ReadOnlyMemory<byte> world)
    {
        var definitions = _ReadAssets(assets);
        var placements = _ReadWorld(world);
        var templates = placements.Where(item => item.Instance.Id == item.Instance.Definition && item.Mask != EMPTY)
            .GroupBy(item => item.Instance.Id, item => item.Mask)
            .ToDictionary(group => group.Key, group => _TemplateMask(group));
        return placements.Where(item => item.Instance.Placed)
            .Select(item => new HandheldPlacedGeometry(item.Instance, _MeshId(definitions[item.Instance.Definition], item.Instance.Definition),
                item.Mask != EMPTY ? item.Mask : templates.GetValueOrDefault(item.Instance.Definition)))
            .ToArray();
    }

    private static uint _TemplateMask(IGrouping<uint, uint> group) =>
        group.Distinct().ToArray() is [var mask] ? mask : throw new InvalidDataException($"Conflicting light masks for geometry template {group.Key}.");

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

    private static Placement[] _ReadWorld(ReadOnlyMemory<byte> world)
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

    private static Placement _Instance(HandheldCookedChunk instance)
    {
        if (instance.Children().Where(chunk => chunk.Tag == INSTANCE_HEADER).ToArray() is not [var header])
            throw new InvalidDataException("Expected one geometry instance header.");

        var data = header.Payload.Span;
        return new(HandheldGeometryInstance.Read(data), HandheldGeometryInstance.ReadLightMask(data));
    }

    private static uint? _MeshId(IEnumerable<HandheldGeometry> matches, uint id) => matches.ToArray() switch
    {
        [] => null,
        [var definition] => definition.Mesh,
        _ => throw new InvalidDataException($"Ambiguous handheld geometry definition {id}.")
    };
}
