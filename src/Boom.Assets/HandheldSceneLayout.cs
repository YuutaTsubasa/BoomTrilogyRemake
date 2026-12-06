namespace Boom.Remake.Assets;

public readonly record struct HandheldPlacedGeometry(HandheldGeometryInstance Instance, uint? MeshId);

public static class HandheldSceneLayout
{
    private const string GEOMETRY = "GEOB", INSTANCE = "GINS", INSTANCE_HEADER = "GINH";

    public static HandheldPlacedGeometry[] Read(ReadOnlyMemory<byte> assets, ReadOnlyMemory<byte> world)
    {
        var definitions = HandheldCookedChunk.Assets(assets).Where(chunk => chunk.Tag == GEOMETRY)
            .Select(HandheldGeometry.Read).OfType<HandheldGeometry>().ToLookup(definition => definition.Id);
        return HandheldCookedChunk.World(world).Where(chunk => chunk.Tag == INSTANCE)
            .Select(_Instance).Where(instance => instance.Placed)
            .Select(instance => new HandheldPlacedGeometry(instance, _MeshId(definitions[instance.Definition], instance.Definition)))
            .ToArray();
    }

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
