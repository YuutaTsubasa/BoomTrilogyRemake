using System.Collections.Immutable;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class OpeningStageCook
{
    private const string MISSION = "levels/level01_lyricstomb/mission_mission0.xml", SECOND_ROAD = "S01_Road_02", PAD = "brbJumpPadRoad_01";
    private const string MIDDLE = "L01-01b", LAST = "L01-01c", DESIGN = "S01_Design", COLLECTIBLES = "S01_Collectibles";

    public static OpeningStage Read(string levelArchive, Stream recipe)
    {
        var source = new ArenaCookSource(levelArchive);
        var mission = source.Required(MISSION).ToArray();
        var opening = Import(CryOpeningImporter.Read);
        var first = Import(stream => CryRoadImporter.Read(stream, opening.Road));
        var second = Import(stream => CryRoadImporter.Read(stream, SECOND_ROAD));
        var pad = Import(stream => CryLaunchPadImporter.Read(stream, PAD));
        var films = new[] { MIDDLE, LAST }.Select(name => Import(stream => CryChaseFilmImporter.Read(stream, name))).ToImmutableArray();
        var rings = Import(stream => CryChaseRingImporter.Read(stream, [DESIGN, COLLECTIBLES]));
        var battle = Import(stream => CryBattleImporter.Read(stream, LAST));
        return new(OpeningStage.SCHEMA, opening, first, pad, second, films, rings, battle, ArenaTerrainCook.Read(source, recipe));

        T Import<T>(Func<Stream, T> read)
        {
            using var stream = new MemoryStream(mission, false);
            return read(stream);
        }
    }
}
