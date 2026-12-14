using System.Text.Json;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CardMovieCaptionChecks
{
    private const string APP = "Boom.AssetLinks.dll", IMPORT = "import-cci", WAVE = "import-cci-wav", PACK = "pack-local";
    private const string CARD = "test.cci", RECIPES = "recipes", OUTPUT = "imported", BUNDLE = "test.boomassets";
    private const string LINK = ".asset.json", JSON = ".json", STRINGS = "GUI/Strings_English.str", TUNING = "Scripts/Tuning.xmb";
    private const string ACTOR = "TestActor", TEXT = "世界";
    private const int SUCCESS = 0, FAILURE = 1, START = 250, END = 1250;
    private const uint RGB = 0x123456;
    private static readonly JsonSerializerOptions CAPTION_JSON = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true };
    private const string HELLO_SUBTITLE_XMLB = "584d4c42040000004e334453900000000100000018000000e2782600000000000000000001000000"
        + "300000000000000034000000183cd5b3000000001800000000000400000000004c000000cd4a2700"
        + "6c000000943deab7700000001154689274000000dfeb13b3800000000000803e0000803fb2201704"
        + "68656c6c6f0000008380d55f546573744163746f72000000";
    private const string ACTOR_COLOR_XMLB = "584d4c42040000004e334453680000000100000018000000074b0100000000000000000000000200"
        + "00000000300000008b722400400000005199da0464000000a2e720a94d6f7669652e537562746974"
        + "6c65436f6c6f722e546573744163746f72000000123456ff";

    [TestMethod]
    [DataRow("CTR-P-BSYE", "sc.movie.intro.captions.en", "Scripts/Movies/MOV_Intro.xmb")]
    [DataRow("CTR-P-BS6E", "fi.movie.intro.captions.en", "Scripts/Movies/MOV01_FireIceIntro.xmb")]
    public void ImportsCaptionTimingTextAndColorIntoLocalBundle(string product, string id, string script)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var links = directory.CreateSubdirectory(RECIPES);
            var recipe = Path.Combine(links.FullName, id + LINK);
            File.Copy(Path.Combine(AppContext.BaseDirectory, RECIPES, id + LINK), recipe);
            var card = Path.Combine(directory.FullName, CARD);
            var movie = (script, Convert.FromHexString(HELLO_SUBTITLE_XMLB));
            var strings = (STRINGS, Convert.FromHexString(HandheldStringTableChecks.FIXTURE));
            File.WriteAllBytes(card, CardFilesFixture.Image(product, movie, strings, (TUNING, Convert.FromHexString(ACTOR_COLOR_XMLB))));
            Run(WAVE, CARD, recipe, OUTPUT).ExpectExit(FAILURE);
            Run(IMPORT, CARD, recipe, OUTPUT).ExpectExit(SUCCESS);
            Run(PACK, RECIPES, OUTPUT, BUNDLE).ExpectExit(SUCCESS);
            using var bundle = new LocalBundleReader(Path.Combine(directory.FullName, BUNDLE));
            bundle.Verify();
            var bytes = bundle.Read(id);
            var cues = JsonSerializer.Deserialize<MovieCaption[]>(bytes, CAPTION_JSON);
            Assert.IsNotNull(cues);
            Assert.AreEqual(new MovieCaption(START, END, ACTOR, TEXT, RGB), cues.Single());

            File.WriteAllBytes(card, CardFilesFixture.Image(product, movie, strings));
            var failed = Run(IMPORT, CARD, recipe, OUTPUT);
            failed.ExpectExit(FAILURE);
            Assert.Contains(Path.GetFileName(TUNING), failed.Error);
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(Path.Combine(directory.FullName, OUTPUT, id + JSON)));
        }
        finally { directory.Delete(recursive: true); }

        CheckProcess Run(params string[] args) => CheckProcess.Dotnet(directory.FullName, [Path.Combine(AppContext.BaseDirectory, APP), ..args]);
    }
}
