using System.Collections.Immutable;
using System.Text.Json;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class OpeningStageCook
{
    private const string MISSION = "levels/level01_lyricstomb/mission_mission0.xml", SECOND_ROAD = "S01_Road_02", PAD = "brbJumpPadRoad_01";
    private const string MOVIES = "levels/level01_lyricstomb/moviedata.xml";
    private static readonly string[] COLLAPSES = ["S01_3A", "S01_3A2"];
    private const string MIDDLE = "L01-01b", LAST = "L01-01c", DESIGN = "S01_Design", COLLECTIBLES = "S01_Collectibles";

    public static OpeningStage Read(Stream assetLink, Stream terrainRecipe, Func<string, ReadOnlyMemory<byte>> readDiscFile)
    {
        var link = JsonSerializer.Deserialize<AssetLink>(assetLink, AssetLink.JSON);
        link.Validate();
        if (link.Kind != AssetKind.OpeningStage)
            throw new InvalidDataException($"Expected a Wii U opening stage recipe: {link.Id}.");

        return _Read(new ArenaCookSource(readDiscFile(link.Source)), terrainRecipe);
    }

    public static OpeningStage Read(string levelArchive, Stream recipe) => _Read(new ArenaCookSource(levelArchive), recipe);

    private static OpeningStage _Read(ArenaCookSource source, Stream recipe)
    {
        var mission = source.Required(MISSION).ToArray();
        var opening = Import(CryOpeningImporter.Read);
        var first = Import(stream => CryRoadImporter.Read(stream, opening.Road));
        var second = Import(stream => CryRoadImporter.Read(stream, SECOND_ROAD));
        var pad = Import(stream => CryLaunchPadImporter.Read(stream, PAD));
        var films = new[] { MIDDLE, LAST }.Select(name => Import(stream => CryChaseFilmImporter.Read(stream, name))).ToImmutableArray();
        var rings = Import(stream => CryChaseRingImporter.Read(stream, [DESIGN, COLLECTIBLES]));
        var boosts = Import(stream => CryBoostPadImporter.Read(stream, DESIGN));
        var battle = Import(stream => CryBattleImporter.Read(stream, LAST));
        var checkpoints = Import(CryCheckpointImporter.Read);
        var crowns = Import(CryCrownImporter.Read);
        var tubes = Import(CryTubeRideImporter.Read);
        var camera = Import(stream => CryChaseCameraImporter.Read(stream, opening.Movie));
        var movies = source.Required(MOVIES).ToArray();
        var sequences = COLLAPSES.Select(name => Import(stream =>
        {
            using var timeline = new MemoryStream(movies, false);
            return CryChaseSequenceImporter.Read(stream, timeline, name);
        })).ToImmutableArray();
        var tips = Import(stream => CryChaseTipImporter.Read(stream, [first, second]));
        return new OpeningStage(OpeningStage.SCHEMA, opening, first, pad, second, films, rings, battle, ArenaTerrainCook.Read(source, recipe), checkpoints, crowns, tubes,
            camera, boosts) { Tips = tips, Sequences = sequences };

        T Import<T>(Func<Stream, T> read)
        {
            using var stream = new MemoryStream(mission, false);
            return read(stream);
        }
    }
}
