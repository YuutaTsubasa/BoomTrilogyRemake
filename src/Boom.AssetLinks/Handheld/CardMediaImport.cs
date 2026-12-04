using System.Text.Json;
using Boom.Remake.Images;

namespace Boom.Remake.Assets.Handheld;

internal static class CardMediaImport
{
    private const string FSB = ".fsb", FEV = ".fev", SC = "CTR-P-BSY", FI = "CTR-P-BS6";
    private const string TUNING = "/Scripts/Tuning.xmb";
    private const char SLASH = '/', EXTENSION = '.';
    private const int REGION_LENGTH = 1, AFTER_SEPARATOR = 1;

    public static AssetLink Recipe(string recipe, bool waveOnly)
    {
        var link = RecipeDirectory.ReadFile(recipe);
        if (!waveOnly && link.Kind is AssetKind.LevelIndex or AssetKind.CampaignMap or AssetKind.IslandNavigation)
            return link;

        if (link.Game == Game.Rol)
            throw new InvalidDataException("Card import requires a 3DS recipe.");

        if (!waveOnly && link.Kind == AssetKind.TreasureIndex)
            return link;

        if (link.Kind == AssetKind.Sample && link.Format == AssetFormat.Wav
            && (link.Source.EndsWith(FSB, StringComparison.OrdinalIgnoreCase) || link.Source.EndsWith(FEV, StringComparison.OrdinalIgnoreCase)))
            return link;

        return !waveOnly && link.Kind is AssetKind.Texture or AssetKind.SoundEvent or AssetKind.MovieCaptions or AssetKind.Movie
            ? link : throw new InvalidDataException($"Unsupported card conversion for {link.Id}.");
    }

    public static Action<Stream> Read(string image, AssetLink link)
    {
        if (link.Kind == AssetKind.Movie)
            return output =>
            {
                using var source = new CardAssetReader(image);
                _CheckGame(source, link);
                CardMovieImport.Write(source, link.Source, output);
            };

        using var card = new CardAssetReader(image);
        _CheckGame(card, link);

        if (link.Kind == AssetKind.MovieCaptions)
        {
            var script = HandheldScriptReader.Read(card.Read(link.Source, _Metadata));
            var strings = HandheldStringTable.Read(card.Read(MovieCaptionRecipe.Strings(link), _Metadata));
            var tuning = HandheldScriptReader.Read(card.Read(TUNING, _Metadata));
            var captions = HandheldCaptionColors.Apply(HandheldMovieCaptions.Read(script, strings), tuning);
            return destination => JsonSerializer.Serialize(destination, captions, AssetLink.JSON);
        }

        if (link.Kind == AssetKind.Texture)
        {
            var texture = card.Read(link.Source, (source, length) => AsanTexture.Read(source, length, link.Parameters.Selector!));
            return destination => destination.Write(PngImage.Encode(texture));
        }

        if (link.Kind == AssetKind.TreasureIndex)
        {
            var levels = HandheldScriptReader.Read(card.Read(link.Source, _Metadata));
            var index = CardTreasureIndex.Read(card, levels);
            return destination => JsonSerializer.Serialize(destination, index, AssetLink.JSON);
        }

        if (link.Kind == AssetKind.SoundEvent)
        {
            var project = new FevEventProject(card.Read(link.Source, _Metadata));
            var source = project.Read(link.Parameters.Selector!);
            return new PcmEvent(link.Parameters.WaveId!, source.Bank, source.Sample, source.Mode).Write;
        }

        if (link.Kind == AssetKind.IslandNavigation)
        {
            const string TEXT = "/GUI/Strings_English.str";
            var script = HandheldScriptReader.Read(card.Read(link.Source, _Metadata));
            var strings = HandheldStringTable.Read(card.Read(TEXT, _Metadata));
            var navigation = CrystalMapNavigation.Read(script, strings.Resolve);
            return output => JsonSerializer.Serialize(output, navigation, AssetLink.JSON);
        }

        if (link.Kind == AssetKind.CampaignMap)
        {
            const string LISTING = "/Scripts/LevelList.xmb", RECORDS = "/Scripts/LevelRecords.xmb", ENGLISH = "/GUI/Strings_English.str";
            var graph = HandheldScriptReader.Read(card.Read(link.Source, _Metadata));
            var levels = CardLevelDirectory.Read(card, HandheldScriptReader.Read(card.Read(LISTING, _Metadata)));
            var strings = HandheldStringTable.Read(card.Read(ENGLISH, _Metadata));
            IEnumerable<HandheldScriptNode>? records = link.Game == Game.Sc ? HandheldScriptReader.Read(card.Read(RECORDS, _Metadata)) : null;
            var map = HandheldCampaignMap.Read(graph, levels, strings.Resolve, records);
            return output => JsonSerializer.Serialize(output, map, AssetLink.JSON);
        }

        if (link.Kind == AssetKind.LevelIndex)
        {
            var listing = HandheldScriptReader.Read(card.Read(link.Source, _Metadata));
            var directory = CardLevelDirectory.Read(card, listing);
            return output => JsonSerializer.Serialize(output, directory, AssetLink.JSON);
        }

        var wave = _Wave(card, link);
        return destination => PcmWaveWriter.Write(destination, wave.SampleRate, wave.Channels, wave.Samples, wave.Loop);
    }

    private static void _CheckGame(CardAssetReader card, AssetLink link)
    {
        var expected = link.Game == Game.Sc ? SC : FI;
        if (card.ProductCode.Length != expected.Length + REGION_LENGTH || !card.ProductCode.StartsWith(expected, StringComparison.Ordinal))
            throw new InvalidDataException($"Card {card.ProductCode} does not match recipe {link.Id}.");
    }

    private static PcmWave _Wave(CardAssetReader card, AssetLink link)
    {
        var path = link.Source;
        var name = link.Parameters.Selector!;
        if (path.EndsWith(FEV, StringComparison.OrdinalIgnoreCase))
        {
            var project = new FevMusicProject(card.Read(path, _Metadata));
            name = project.Sample(name);
            var directory = path[..(path.LastIndexOf(SLASH) + AFTER_SEPARATOR)];
            path = directory + project.Bank + FSB;
        }
        return card.Read(path, (source, length) => Fsb5DspBank.ReadSample(source, length, name));
    }

    private static byte[] _Metadata(Stream source, long length)
    {
        if (length > Array.MaxLength)
            throw new InvalidDataException("Card metadata exceeds the maximum .NET array length.");

        var bytes = new byte[(int)length];
        source.ReadExactly(bytes);
        return bytes;
    }

    public static void Write(string image, string recipe, string directory, AssetLink link, Action<Stream> write)
    {
        var destination = Path.GetFullPath(Path.Combine(directory, link.Id + EXTENSION + RecipeEnum<AssetFormat>.Name(link.Format)));
        if (destination.Equals(Path.GetFullPath(image), StringComparison.OrdinalIgnoreCase) || destination.Equals(Path.GetFullPath(recipe), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Asset destination must differ from the input files.");

        _Write(destination, write);
        Console.WriteLine($"{link.Id} -> {destination}");
    }

    private static void _Write(string destination, Action<Stream> write)
    {
        var directory = Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = Path.Combine(directory.FullName, Path.GetRandomFileName());
        var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file)
                write(file);
            File.Move(temporary, destination, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }
}
