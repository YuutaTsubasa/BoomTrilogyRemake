using Boom.Remake.Images;

namespace Boom.Remake.Assets.WiiU;

internal static class WudTextureImport
{
    private const int START = 0;
    public static void Run(string image, string discKey, string commonKey, string recipe, string directory)
    {
        var link = RecipeDirectory.ReadFile(recipe);
        if (link.Game != Game.Rol || link.Kind != AssetKind.Texture || link.Format != AssetFormat.Png)
            throw new InvalidDataException("Wii U atlas import requires a Rise of Lyric texture recipe.");

        using var volume = new WuxStream(image);
        using var reader = WudKeyFile.Read(discKey, disc => WudKeyFile.Read(commonKey, common => WudGame.Open(volume, disc, common)));
        var file = reader.Table.Files.FirstOrDefault(item => item.Path == link.Source)
            ?? throw new FileNotFoundException($"Missing game archive {link.Source}.", link.Source);
        if (file.Length > Array.MaxLength)
            throw new InvalidDataException("Game archive exceeds the maximum .NET array length.");

        using var archive = new MemoryStream((int)file.Length);
        reader.CopyTo(file.Path, archive);
        var entries = CryArchive.Read(archive.GetBuffer().AsMemory(START, (int)archive.Length));
        var entry = CryArchive.FindDefault(entries, link.Parameters.Selector!);
        var picture = DdsAtlas.Decode(entry.Decode().Span);
        ImportedAsset.Write(directory, link, output => output.Write(PngImage.Encode(picture)), image, discKey, commonKey, recipe);
    }
}
