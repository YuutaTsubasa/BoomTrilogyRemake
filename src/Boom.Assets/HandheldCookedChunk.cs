namespace Boom.Remake.Assets;

public readonly record struct HandheldCookedChunk(string Tag, ReadOnlyMemory<byte> Payload)
{
    private const string ASSETS = "ASAN", WORLD = "ASWW", FORM = "FORM", DATABASE = "ASDB", PROFILE = "PROF";

    public IEnumerable<HandheldCookedChunk> Children() => Children(Payload);

    public static IEnumerable<HandheldCookedChunk> Children(ReadOnlyMemory<byte> archive) => new HandheldArchiveDirectory(archive).Roots().Select(region => new HandheldCookedChunk(region.Tag,
            archive.Slice((int)region.Offset, (int)region.Bytes)));

    public static IEnumerable<HandheldCookedChunk> Assets(ReadOnlyMemory<byte> archive)
    {
        var root = Children(archive).Single(c => c.Tag is ASSETS or FORM);
        return root.Tag == FORM ? _Profiles(root) : root.Children().Single(c => c.Tag == DATABASE).Children();
    }

    public static IEnumerable<HandheldCookedChunk> World(ReadOnlyMemory<byte> archive)
    {
        var root = Children(archive).Single(c => c.Tag is WORLD or FORM);
        return _Profiles(root.Tag == FORM ? root : root.Children().Single(c => c.Tag == FORM));
    }

    private static IEnumerable<HandheldCookedChunk> _Profiles(HandheldCookedChunk form) =>
        form.Children().Where(c => c.Tag == PROFILE).SelectMany(c => c.Children());
}
