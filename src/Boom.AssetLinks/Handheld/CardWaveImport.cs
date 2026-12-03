namespace Boom.Remake.Assets.Handheld;

internal static class CardWaveImport
{
    private const string FSB = ".fsb", FEV = ".fev", WAV = ".wav", SC = "CTR-P-BSY", FI = "CTR-P-BS6";
    private const char SLASH = '/';
    private const int REGION_LENGTH = 1, AFTER_SEPARATOR = 1;

    public static AssetLink Recipe(string recipe)
    {
        var link = RecipeDirectory.ReadFile(recipe);
        if (link.Game == Game.Rol || link.Kind != AssetKind.Sample || link.Format != AssetFormat.Wav
            || !(link.Source.EndsWith(FSB, StringComparison.OrdinalIgnoreCase) || link.Source.EndsWith(FEV, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Expected a 3DS sample recipe with an FSB or FEV source and WAV output.");

        return link;
    }

    public static PcmWave Read(string image, AssetLink link)
    {
        using var card = new CardAssetReader(image);
        var expected = link.Game == Game.Sc ? SC : FI;
        if (card.ProductCode.Length != expected.Length + REGION_LENGTH || !card.ProductCode.StartsWith(expected, StringComparison.Ordinal))
            throw new InvalidDataException($"Card {card.ProductCode} does not match recipe {link.Id}.");

        var path = link.Source;
        var name = link.Parameters.Selector!;
        if (path.EndsWith(FEV, StringComparison.OrdinalIgnoreCase))
        {
            var project = card.Read(path, (source, length) =>
            {
                if (length > Array.MaxLength)
                    throw new InvalidDataException("FEV metadata exceeds the maximum .NET array length.");

                var bytes = new byte[(int)length];
                source.ReadExactly(bytes);
                return new FevMusicProject(bytes);
            });
            name = project.Sample(name);
            var directory = path[..(path.LastIndexOf(SLASH) + AFTER_SEPARATOR)];
            path = directory + project.Bank + FSB;
        }
        return card.Read(path, (source, length) => Fsb5DspBank.ReadSample(source, length, name));
    }

    public static void Write(string image, string recipe, string directory, AssetLink link, PcmWave wave)
    {
        var destination = Path.GetFullPath(Path.Combine(directory, link.Id + WAV));
        if (destination.Equals(Path.GetFullPath(image), StringComparison.OrdinalIgnoreCase) || destination.Equals(Path.GetFullPath(recipe), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("WAV destination must differ from the input files.");

        _Write(destination, wave);
        Console.WriteLine($"{link.Id} -> {destination}");
    }

    private static void _Write(string destination, PcmWave wave)
    {
        var directory = Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = Path.Combine(directory.FullName, Path.GetRandomFileName());
        var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file)
                PcmWaveWriter.Write(file, wave.SampleRate, wave.Channels, wave.Samples, wave.Loop);
            File.Move(temporary, destination, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }
}
