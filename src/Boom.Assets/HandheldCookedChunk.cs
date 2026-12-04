namespace Boom.Remake.Assets;

public sealed record HandheldCookedChunk(string Tag, ReadOnlyMemory<byte> Payload)
{
    public IEnumerable<HandheldCookedChunk> Children() => Children(Payload);

    public static IEnumerable<HandheldCookedChunk> Children(ReadOnlyMemory<byte> archive) =>
        _Slices(archive, new HandheldArchiveDirectory(archive).Roots());

    public static IEnumerable<HandheldCookedChunk> Assets(ReadOnlyMemory<byte> archive) =>
        _Slices(archive, new HandheldArchiveDirectory(archive).Assets());

    public static IEnumerable<HandheldCookedChunk> World(ReadOnlyMemory<byte> archive) =>
        _Slices(archive, new HandheldArchiveDirectory(archive).World());

    private static IEnumerable<HandheldCookedChunk> _Slices(ReadOnlyMemory<byte> archive, IEnumerable<HandheldChunkRegion> regions) =>
        regions.Select(region => new HandheldCookedChunk(region.Tag, archive.Slice((int)region.Offset, (int)region.Bytes)));
}
