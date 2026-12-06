using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Boom.Remake.Engine;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.AotChecks;

internal sealed class SampleSave(string label, int score)
{
    public string Label { get; } = label;
    public int Score { get; } = score;
}

[JsonSerializable(typeof(SampleSave))]
internal sealed partial class SampleSaveJsonContext : JsonSerializerContext;

[TestClass]
public sealed class EngineAotChecks
{
    private const int ZERO = 0, ONE = 1, TWO = 2, THREE = 3, SCORE = 42, FULL_PERCENT = 100;
    private const float LENGTH = 24f, PAD_AT = 4f, WIDTH = 2f, SPEED = 20f, QUARTER = .25f, TETHER = 6f, FOV = 60f;
    private const string TEMP_PREFIX = "boom-engine-aot-", HEX = "N", SAVE_FILE = "slot.json", LABEL = "shore";
    private const string INTRO = "intro", MIDDLE = "middle", LAST = "last", MUSIC = "chase", ARENA_MUSIC = "battle";
    private const string FIRST = "road A", SECOND = "road B", HERO = "Sonic", SWORDSMAN = "BrbCommando|Swordsman";
    private const string LEVEL = "L01_Tomb", EXIT = "exit", ARRIVAL = "start", CROWN = "L01_Crown_1", SHOT = "shot";
    private const string RING_UPPER = "Z-ring", RING_LOWER = "a-ring";
    private const string MISSING_HALF_WIDTH = """{"name":"road A","points":[]}""";
    private const string OPENING_PROPERTY = "opening";
    private const string UNKNOWN_VERSION = """{"Version":2,"State":{}}""";
    private const string EMPTY_STATE = """{"Version":1,"State":null}""";
    private const string NULL_JSON = "null";
    private const string TRUNCATED = """{"Version":1,"State":""";
    private const string LYRIC_GAME = "lyric", CRYSTAL_GAME = "crystal", FIRE_ICE_GAME = "fire-ice", BYGONE = "Bygone";
    private const string LYRIC_SAVE = """{"Version":1,"State":{"Current":"Bygone","State":{"Completion":{"Rings":50,"TeamUpgradeLevels":1},"Stats":["L01_Chest_1"]}}}""";
    private const string CRYSTAL_LEGACY_SAVE = """{"Version":1,"State":{"Current":"Bygone","CrystalCounts":{"Blueprints":48,"CrystalShards":40,"RingAndTimeTokens":36,"Badges":34,"SequenceSteps":61}}}""";
    private const string FIRE_ICE_COUNTS_SAVE = """{"Version":1,"State":{"Current":"Kodiak","FireIceCounts":{"Paintings":36,"Levels":74,"PerfectLevels":74,"Hammers":70,"Junk":60,"Mechs":11}}}""";
    private const string CRYSTAL_WALLET_SAVE = """{"Version":1,"State":{"Current":"Bygone","Cleared":["Bygone/ZoneA"],"AdventureRecords":{"Bygone/ZoneA":{"RingToken":true,"TimeToken":true}},"ToyWallet":{"Tokens":5,"RegularToys":60,"SpecialToy":true}}}""";
    private const string FIRE_ICE_RECORDS_SAVE = """{"Version":1,"State":{"Current":"Kodiak","Cleared":[],"FireIceRecords":{"Kodiak":{"MostRings":50,"FastestTicks":120,"PaintingPods":["PodA"]}},"FireIceMechs":["Sub"]}}""";

    [TestMethod]
    public void RoundTripsLyricStagesAndChaseStoryStateWithoutJsonReflection()
    {
        Assert.IsFalse(JsonSerializer.IsReflectionEnabledByDefault);
        var stage = _OpeningStage();
        using var openingStream = new MemoryStream();
        stage.Write(openingStream);
        openingStream.Position = ZERO;
        var restoredOpening = OpeningStage.Read(openingStream);
        Assert.AreEqual(FIRST, restoredOpening.FirstRoad.Name);
        Assert.AreEqual(LAST, restoredOpening.Battle.Movie);
        Assert.AreEqual(stage.Terrain.Faces.Single().A, restoredOpening.Terrain.Faces.Single().A);
        Assert.AreEqual(TETHER, restoredOpening.Camera?.StartTether);

        using var missingField = new MemoryStream(Encoding.UTF8.GetBytes(MISSING_HALF_WIDTH));
        Assert.ThrowsExactly<JsonException>(() => RoadDefinition.Read(missingField));

        openingStream.Position = ZERO;
        var strictObject = JsonNode.Parse(openingStream)!.AsObject();
        strictObject[OPENING_PROPERTY] = null;
        using var nullOpening = new MemoryStream(Encoding.UTF8.GetBytes(strictObject.ToJsonString()));
        Assert.ThrowsExactly<JsonException>(() => OpeningStage.Read(nullOpening));

        var level = new LevelStage(LevelStage.SCHEMA, LEVEL, stage.Terrain,
            [new(EXIT, [_Trigger(ONE)], null, LEVEL, ZERO)],
            [new(ARRIVAL, ZERO, Vector3.Zero, ZERO)],
            stage.Rings, [new(CROWN, Vector3.UnitZ)]);
        using var levelStream = new MemoryStream();
        level.Write(levelStream);
        levelStream.Position = ZERO;
        var restoredLevel = LevelStage.Read(levelStream);
        Assert.AreEqual(LEVEL, restoredLevel.Level);
        Assert.AreEqual(ARRIVAL, restoredLevel.Arrivals.Single().Name);
        Assert.AreEqual(CROWN, restoredLevel.Crowns.Single().Stat);

        var ridingState = stage.Begin().State with { Rings = stage.Begin().State.Rings.Union([RING_LOWER, RING_UPPER]) };
        using var ridingStream = new MemoryStream();
        ridingState.Write(ridingStream);
        ridingStream.Position = ZERO;
        var restoredRiding = ChaseStoryState.Read(ridingStream);
        Assert.IsTrue(restoredRiding.Rider is ChaseSegment.Riding);
        Assert.AreEqual(RING_UPPER, restoredRiding.Rings.First());
        Assert.AreEqual(RING_LOWER, restoredRiding.Rings.Last());

        var flyingState = ridingState with { Rider = new ChaseSegment.Flying(Vector3.UnitY, TWO) };
        using var flyingStream = new MemoryStream();
        flyingState.Write(flyingStream);
        flyingStream.Position = ZERO;
        var restoredFlying = ChaseStoryState.Read(flyingStream);
        Assert.AreEqual(new ChaseSegment.Flying(Vector3.UnitY, TWO), restoredFlying.Rider);
    }

    [TestMethod]
    public void ReadsAndWritesSaveFilesAndProgressWithoutJsonReflection()
    {
        Assert.IsFalse(JsonSerializer.IsReflectionEnabledByDefault);
        var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), TEMP_PREFIX + Guid.NewGuid().ToString(HEX))).FullName;
        try
        {
            var path = Path.Combine(root, SAVE_FILE);
            var save = new SaveFile<SampleSave>(path, SampleSaveJsonContext.Default.SampleSave);
            Assert.IsNull(save.Read());
            save.Write(new(LABEL, SCORE));
            var restored = save.Read();
            Assert.IsNotNull(restored);
            Assert.AreEqual((LABEL, SCORE), (restored.Label, restored.Score));

            Array.ForEach([UNKNOWN_VERSION, EMPTY_STATE, NULL_JSON], bad =>
            {
                File.WriteAllText(path, bad);
                Assert.ThrowsExactly<InvalidDataException>(() => save.Read());
            });
            File.WriteAllText(path, TRUNCATED);
            var parseError = Assert.ThrowsExactly<InvalidDataException>(() => save.Read());
            Assert.IsInstanceOfType<JsonException>(parseError.InnerException);

            var lyricSlot = _WriteSlot(root, LYRIC_GAME, ONE, LYRIC_SAVE);
            var lyricProgress = LyricSaveCard.Read(lyricSlot, () => null);
            Assert.IsNotNull(lyricProgress);
            Assert.AreEqual(BYGONE, lyricProgress.Value.Level);

            var crystalLegacy = _WriteSlot(root, CRYSTAL_GAME, ONE, CRYSTAL_LEGACY_SAVE);
            var legacyProgress = SaveCardProgress.Read(crystalLegacy);
            Assert.AreEqual(FULL_PERCENT, legacyProgress?.Percent);

            var fireCounts = _WriteSlot(root, FIRE_ICE_GAME, ONE, FIRE_ICE_COUNTS_SAVE);
            var fireProgress = SaveCardProgress.Read(fireCounts);
            Assert.AreEqual(FULL_PERCENT, fireProgress?.Percent);

            var crystalWallet = _WriteSlot(root, CRYSTAL_GAME, TWO, CRYSTAL_WALLET_SAVE);
            var walletProgress = SaveCardProgress.Read(crystalWallet);
            Assert.IsNotNull(walletProgress?.Percent);
            Assert.IsGreaterThan(ZERO, walletProgress.Value.Percent.Value);

            var fireRecords = _WriteSlot(root, FIRE_ICE_GAME, TWO, FIRE_ICE_RECORDS_SAVE);
            var recordsProgress = SaveCardProgress.Read(fireRecords, new Dictionary<string, Dictionary<string, string>>());
            Assert.IsNotNull(recordsProgress?.Percent);
            Assert.IsGreaterThan(ZERO, recordsProgress.Value.Percent.Value);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static SaveSlotFiles _WriteSlot(string root, string game, int slot, string content)
    {
        var files = new SaveSlotFiles(root, game, slot);
        Directory.CreateDirectory(Path.GetDirectoryName(files.Path)!);
        File.WriteAllText(files.Path, content);
        return files;
    }

    private static OpeningStage _OpeningStage()
    {
        var first = _Road(FIRST, ZERO, LENGTH);
        var second = _Road(SECOND, LENGTH, LENGTH + LENGTH);
        var opening = new ChaseOpening(INTRO, MUSIC, FIRST, Vector3.Zero);
        var pad = new ChaseLaunchPad(Vector3.UnitY * PAD_AT, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ,
            -Vector3.One, Vector3.One, Vector3.UnitY * LENGTH, SPEED, QUARTER);
        var middle = new ChaseFilmCue(MIDDLE, null, _Trigger(ONE), ONE);
        var arrival = new ChaseArrival(HERO, Vector3.UnitX * LENGTH, ZERO, ONE);
        var last = new ChaseFilmCue(LAST, ARENA_MUSIC, _Trigger(LENGTH + ONE), ZERO, arrival);
        var rings = new ChaseRings([new(FIRST, Vector3.UnitY), new(SECOND, Vector3.UnitY * LENGTH)]);
        var spawn = new ArenaSpawn(new(ONE, ONE, ZERO), SWORDSMAN, Vector3.Zero, ZERO, ZERO, ONE, ZERO);
        var next = spawn with { Id = new(THREE, THREE, ZERO), Wave = ONE, ActivationTick = ZERO };
        var battle = new ArenaBattlePlan(new([spawn]), new([next]), ONE, LAST, ARENA_MUSIC);
        var terrain = new ArenaTerrain([new(Vector3.Zero, Vector3.UnitX, Vector3.UnitY)], []);
        var aim = new RoadCameraAim(ZERO, ZERO, ZERO, false, false, false, QUARTER);
        var fixedShot = new FixedCameraShot(SHOT, Vector3.UnitZ, Vector3.UnitY, Vector3.UnitZ, FOV, ZERO, ZERO);
        var camera = new ChaseCameraPlan(aim, TETHER, [new(SHOT, _Trigger(TWO), aim, TETHER, ZERO, fixedShot, null)]);
        return new(OpeningStage.SCHEMA, opening, first, pad, second, [middle, last], rings, battle, terrain, Camera: camera);
    }

    private static ChaseTrigger _Trigger(float y) => new(Vector3.UnitY * y, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ,
        -Vector3.One * QUARTER, Vector3.One * QUARTER);

    private static RoadDefinition _Road(string name, float from, float to)
    {
        var a = Vector3.UnitY * from;
        var b = Vector3.UnitY * to;
        return new(name, WIDTH, [new(a, a, a, ZERO), new(b, b, b, ZERO)]);
    }
}
