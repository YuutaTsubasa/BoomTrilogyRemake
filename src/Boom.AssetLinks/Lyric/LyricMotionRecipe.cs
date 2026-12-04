using Boom.Remake.Assets.WiiU;

namespace Boom.Remake.Assets.Lyric;

public static class LyricMotionRecipe
{
    public static void Bake(Stream recipe, Func<string, ReadOnlyMemory<byte>> readDiscFile, ReadOnlyMemory<byte> bindRig, Stream output)
    {
        var link = CryCharacterRecipe.Read(recipe);
        var archive = CryArchive.Read(readDiscFile(link.Archive));
        var entry = CryArchive.DefaultAssets(archive).Where(e => string.Equals(e.Name, link.Database, StringComparison.OrdinalIgnoreCase)).Select(e => (CryArchiveEntry?)e).FirstOrDefault()
            ?? throw new InvalidDataException($"Missing {link.Database} in {link.Archive}.");
        LyricMotionCook.Write(output, bindRig, entry.Decode(), link.Name);
    }
}
