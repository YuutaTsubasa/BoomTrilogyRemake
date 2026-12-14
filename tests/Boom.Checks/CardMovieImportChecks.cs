using System.Diagnostics;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CardMovieImportChecks
{
    private const string APP = "Boom.AssetLinks.dll", IMPORT = "import-cci", WAVE = "import-cci-wav", PACK = "pack-local";
    private const string CARD = "test.cci", RECIPES = "recipes", OUTPUT = "imported", BUNDLE = "test.boomassets";
    private const string MOVIES = "Movies", LINK = ".asset.json", MP4 = ".mp4", CLIP = "input.mp4";
    private const string FFMPEG = "ffmpeg", FFPROBE = "ffprobe", MISMATCH = "does not match recipe", FAILED = "FFmpeg could not convert";
    private const string UNSUPPORTED = "Unsupported card conversion", NEEDS_FFMPEG = "This fixture requires FFmpeg and FFprobe.";
    private const char LINE = '\n';
    private const int SUCCESS = 0, FAILURE = 1;
    private static readonly string[] SIX_TRACKS = [
        "-nostdin", "-v", "error", "-f", "lavfi", "-i", "color=c=blue:s=64x64:r=10:d=0.5",
        "-f", "lavfi", "-i", "anullsrc=r=48000:cl=mono:d=0.5",
        "-map", "0:v", "-map", "1:a", "-map", "1:a", "-map", "1:a", "-map", "1:a", "-map", "1:a", "-map", "1:a",
        "-ar:a:0", "24000", "-ar:a:1", "16000", "-ar:a:2", "48000", "-ar:a:3", "32000", "-ar:a:4", "44100", "-ar:a:5", "22050",
        "-c:v", "mpeg4", "-c:a", "aac", "-threads", "1", CLIP];
    private static readonly string[] CODECS = ["-v", "error", "-show_entries", "stream=codec_name,sample_rate", "-of", "csv=p=0"];
    private static readonly string[] EXPECTED = ["h264", "aac,24000", "aac,16000", "aac,48000", "aac,32000", "aac,44100", "aac,22050"];
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void MovieRequiresGeneralImportAndMatchingCard()
    {
        const string PRODUCT = "CTR-P-BS6E", SC = "sc.movie.intro", NAME = "MOV_Intro.moflex";
        var recipe = _Recipe(SC);
        File.WriteAllBytes(Path.Combine(_directory.FullName, CARD), CardFilesFixture.Image(PRODUCT, MOVIES, (NAME, Array.Empty<byte>())));
        var rejected = _Run(WAVE, CARD, recipe, OUTPUT);
        rejected.ExpectExit(FAILURE);
        Assert.Contains(UNSUPPORTED, rejected.Error);
        var failed = _Run(IMPORT, CARD, recipe, OUTPUT);
        failed.ExpectExit(FAILURE);
        Assert.Contains(MISMATCH, failed.Error);
        Assert.IsFalse(File.Exists(Path.Combine(_directory.FullName, OUTPUT, SC + MP4)));
    }

    [TestMethod]
    [DataRow("CTR-P-BSYE", "sc.movie.intro", "MOV_Intro.moflex")]
    [DataRow("CTR-P-BS6E", "fi.movie.intro", "MOV01_FireIceIntro.moflex")]
    public void ImportsSixTracksInOrderAndPreservesPreviousMovieOnConversionFailure(string product, string id, string name)
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux())
            Assert.Inconclusive(NEEDS_FFMPEG);

        var directory = _directory.FullName;
        var recipe = _Recipe(id);
        var card = Path.Combine(directory, CARD);
        var output = Path.Combine(directory, OUTPUT, id + MP4);
        CheckProcess.Run(new ProcessStartInfo(FFMPEG) { WorkingDirectory = directory }, SIX_TRACKS).ExpectExit(SUCCESS);
        var clip = File.ReadAllBytes(Path.Combine(directory, CLIP));
        File.WriteAllBytes(card, CardFilesFixture.Image(product, MOVIES, (name, clip)));
        _Run(IMPORT, CARD, recipe, OUTPUT).ExpectExit(SUCCESS);
        var streams = CheckProcess.Run(new ProcessStartInfo(FFPROBE), [..CODECS, output]);
        streams.ExpectExit(SUCCESS);
        CollectionAssert.AreEqual(EXPECTED, streams.Output.Trim().Split(LINE, StringSplitOptions.TrimEntries));
        _Run(PACK, RECIPES, OUTPUT, BUNDLE).ExpectExit(SUCCESS);
        using var bundle = new LocalBundleReader(Path.Combine(directory, BUNDLE));
        bundle.Verify();
        var bytes = bundle.Read(id);
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(output));

        File.WriteAllBytes(card, CardFilesFixture.Image(product, MOVIES, (name, Array.Empty<byte>())));
        var failed = _Run(IMPORT, CARD, recipe, OUTPUT);
        failed.ExpectExit(FAILURE);
        Assert.Contains(FAILED, failed.Error);
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(output));
    }

    private string _Recipe(string id)
    {
        var recipe = Path.Combine(_directory.CreateSubdirectory(RECIPES).FullName, id + LINK);
        File.Copy(Path.Combine(AppContext.BaseDirectory, RECIPES, id + LINK), recipe);
        return recipe;
    }

    private CheckProcess _Run(params string[] args) =>
        CheckProcess.Dotnet(_directory.FullName, [Path.Combine(AppContext.BaseDirectory, APP), ..args]);
}
