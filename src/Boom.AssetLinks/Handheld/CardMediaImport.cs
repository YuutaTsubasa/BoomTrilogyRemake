using System.Text.Json;
using Boom.Remake.Images;

namespace Boom.Remake.Assets.Handheld;

internal static class CardMediaImport
{
    private const string FSB = ".fsb", FEV = ".fev", SC = "CTR-P-BSY", FI = "CTR-P-BS6";
    private const string CARD_METADATA = "Card metadata exceeds the maximum .NET array length.";
    private const string TUNING = "/Scripts/Tuning.xmb";
    private const string SCENE_ARCHIVE = "Card scene archive exceeds the maximum .NET array length.";
    private const string FEV_METADATA = "FEV metadata exceeds the maximum .NET array length.";
    private const char SLASH = '/';
    private const int REGION_LENGTH = 1, AFTER_SEPARATOR = 1;

    public static AssetLink Recipe(string recipe, bool waveOnly)
    {
        var link = RecipeDirectory.ReadFile(recipe);
        if (link.Game == Game.Rol)
            throw new InvalidDataException("Card import requires a 3DS recipe.");

        if (!waveOnly && link.Kind is AssetKind.LevelIndex or AssetKind.Scene or AssetKind.LevelStage or AssetKind.MovieCaptions)
            return link;

        if (link.Kind == AssetKind.Sample && link.Format == AssetFormat.Wav
            && (link.Source.EndsWith(FSB, StringComparison.OrdinalIgnoreCase) || link.Source.EndsWith(FEV, StringComparison.OrdinalIgnoreCase)))
            return link;

        return !waveOnly && link.Kind == AssetKind.Texture && link.Format == AssetFormat.Png
            ? link : throw new InvalidDataException($"Unsupported card conversion for {link.Id}.");
    }

    public static Action<Stream> Read(string image, AssetLink link)
    {
        using var card = new CardAssetReader(image);
        var expected = link.Game == Game.Sc ? SC : FI;
        if (card.ProductCode.Length != expected.Length + REGION_LENGTH || !card.ProductCode.StartsWith(expected, StringComparison.Ordinal))
            throw new InvalidDataException($"Card {card.ProductCode} does not match recipe {link.Id}.");

        if (link.Kind == AssetKind.MovieCaptions)
        {
            byte[] ReadMetadata(string path) => card.Read(path, (source, length) => _Metadata(source, length, CARD_METADATA));
            var script = HandheldScriptReader.Read(ReadMetadata(link.Source));
            var strings = HandheldStringTable.Read(ReadMetadata(MovieCaptionRecipe.Strings(link)));
            var tuning = HandheldScriptReader.Read(ReadMetadata(TUNING));
            var captions = HandheldCaptionColors.Apply(HandheldMovieCaptions.Read(script, strings), tuning);
            return output => JsonSerializer.Serialize(output, captions, AssetLink.JSON);
        }

        if (link.Kind == AssetKind.Texture)
        {
            var texture = card.Read(link.Source, (source, length) => AsanTexture.Read(source, length, link.Parameters.Selector!));
            return destination => destination.Write(PngImage.Encode(texture));
        }

        if (link.Kind == AssetKind.LevelStage)
            return CrystalBeachImport.Read(card, link.Source);

        if (link.Kind == AssetKind.Scene)
        {
            var archive = card.Read(link.Source, (source, length) => _Metadata(source, length, SCENE_ARCHIVE));
            return output => AsanSceneCook.WriteWithDiagnostics(output, link.Id, archive, archive, link.Parameters.HiddenTranslucentVolumes);
        }

        if (link.Kind == AssetKind.LevelIndex)
        {
            var listing = HandheldScriptReader.Read(card.Read(link.Source, (source, length) => _Metadata(source, length, CARD_METADATA)));
            var directory = CardLevelDirectory.Read(card, listing);
            return output => JsonSerializer.Serialize(output, directory, AssetLink.JSON);
        }

        var wave = _Wave(card, link);
        return destination => PcmWaveWriter.Write(destination, wave.SampleRate, wave.Channels, wave.Samples, wave.Loop);
    }

    private static PcmWave _Wave(CardAssetReader card, AssetLink link)
    {
        var path = link.Source;
        var name = link.Parameters.Selector!;
        if (path.EndsWith(FEV, StringComparison.OrdinalIgnoreCase))
        {
            var project = new FevMusicProject(card.Read(path, (source, length) => _Metadata(source, length, FEV_METADATA)));
            name = project.Sample(name);
            var directory = path[..(path.LastIndexOf(SLASH) + AFTER_SEPARATOR)];
            path = directory + project.Bank + FSB;
        }

        return card.Read(path, (source, length) => Fsb5DspBank.ReadSample(source, length, name));
    }

    private static byte[] _Metadata(Stream source, long length, string tooLarge)
    {
        if (length > Array.MaxLength)
            throw new InvalidDataException(tooLarge);

        var bytes = new byte[(int)length];
        source.ReadExactly(bytes);
        return bytes;
    }
}
