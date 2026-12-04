using System.Text.Json;
using Boom.Remake.Images;

namespace Boom.Remake.Assets.WiiU;

internal static class WudMediaImport
{
    private const int START = 0;
    private const string ACB = ".acb", AWB = ".awb";

    public static void Run(string image, string discKey, string commonKey, string recipe, string directory)
    {
        var link = RecipeDirectory.ReadFile(recipe);
        var texture = link.Kind == AssetKind.Texture && link.Format == AssetFormat.Png;
        var music = link.Kind == AssetKind.Sample && link.Format == AssetFormat.Wav && link.Source.EndsWith(ACB, StringComparison.OrdinalIgnoreCase);
        var movie = link.Kind == AssetKind.Movie;
        var captions = link.Kind == AssetKind.MovieCaptions;
        if (link.Game != Game.Rol || !(texture || music || movie || captions))
            throw new InvalidDataException("Expected a Wii U atlas, ACB audio, movie or caption recipe.");

        using var volume = new WuxStream(image);
        using var reader = WudKeyFile.Read(discKey, disc => WudKeyFile.Read(commonKey, common => WudGame.Open(volume, disc, common)));
        if (movie)
        {
            ImportedAsset.Write(directory, link, output => BinkMovieImport.Write(reader, link.Source, output), image, discKey, commonKey, recipe);
            return;
        }

        if (captions)
        {
            var archive = _Read(reader, MovieCaptionRecipe.WiiArchive(link));
            var cues = LyricMovieCaptions.FromArchive(archive, link.Source, reader.ReadPrefix(link.Source, LyricMovieCaptions.HEADER));
            ImportedAsset.Write(directory, link, output => JsonSerializer.Serialize(output, cues, AssetLink.JSON), image, discKey, commonKey, recipe);
            return;
        }

        var source = _Read(reader, link.Source);
        var selector = link.Parameters.Selector!;
        if (texture)
        {
            var entry = CryArchive.FindDefault(CryArchive.Read(source), selector);
            var picture = DdsAtlas.Decode(entry.Decode().Span);
            ImportedAsset.Write(directory, link, output => output.Write(PngImage.Encode(picture)), image, discKey, commonKey, recipe);
            return;
        }

        var sheet = new AcbCueSheet(source);
        var wave = sheet.Waves(selector).FirstOrDefault() ?? throw new InvalidDataException($"No audio for cue {selector}.");
        var bank = wave.Streamed ? _Read(reader, Path.ChangeExtension(link.Source, AWB)) : sheet.EmbeddedBank;
        var clip = HcaMusic.Decode(_Track(bank, wave.Id));
        ImportedAsset.Write(directory, link, output => PcmWaveWriter.Write(output, clip.SampleRate, clip.Channels, clip.Samples, clip.Loop),
            image, discKey, commonKey, recipe);
    }

    private static ReadOnlyMemory<byte> _Track(ReadOnlyMemory<byte> bank, int id)
    {
        if (id < START || !System.Runtime.InteropServices.MemoryMarshal.TryGetArray(bank, out var array))
            throw new InvalidDataException("Invalid AFS2 bank or wave ID.");

        using var stream = new MemoryStream(array.Array!, array.Offset, array.Count, writable: false);
        var track = Afs2Bank.Read(stream).Find((uint)id);
        return bank.Slice((int)track.Offset, (int)track.Length);
    }

    private static ReadOnlyMemory<byte> _Read(WudFileReader reader, string path)
    {
        var file = reader.Table.Files.FirstOrDefault(item => item.Path == path)
            ?? throw new FileNotFoundException($"Missing game archive {path}.", path);
        if (file.Length > Array.MaxLength)
            throw new InvalidDataException("Game archive exceeds the maximum .NET array length.");

        using var archive = new MemoryStream((int)file.Length);
        reader.CopyTo(file.Path, archive);
        return archive.GetBuffer().AsMemory(START, (int)archive.Length);
    }
}
