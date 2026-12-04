using Boom.Remake.Assets;
using Boom.Remake.Player;
using Boom.Remake.Player.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class LevelMusicChecks
{
    private const string CHASE = "chase-event", FIGHT = "fight-event", UNKNOWN = "other-event", CHASE_ID = "rol.music.chase", FIGHT_ID = "rol.music.fight";
    private const int RATE = 8000, CHANNELS = 1, FRAMES = 400, LOOP_START = 100, SILENT = 0;

    [TestMethod]
    public void MusicSwitchesWithTheEventLoopsAndStaysSilentWithoutATrack()
    {
        using var output = new MemoryStream();
        PcmWaveWriter.Write(output, RATE, CHANNELS, new short[FRAMES], new SampleLoop(LOOP_START, FRAMES - CHANNELS));
        var wave = output.ToArray();
        var reads = new List<string>();
        var tracks = new Dictionary<string, string> { [CHASE] = CHASE_ID, [FIGHT] = FIGHT_ID };
        using var music = new LevelMusic(id =>
        {
            reads.Add(id);
            return id == CHASE_ID ? wave : null;
        }, tracks);

        music.Update(CHASE);
        Assert.AreEqual(CHASE_ID, music.Playing);
        Assert.IsLessThanOrEqualTo(FRAMES, music.QueuedFrames);
        music.Update(CHASE);
        Assert.AreEqual(CHASE_ID, music.Playing);
        Assert.IsGreaterThan(FRAMES, music.QueuedFrames);
        Assert.HasCount(CHANNELS, reads);

        music.Update(FIGHT);
        Assert.IsNull(music.Playing);
        Assert.AreEqual(SILENT, music.QueuedFrames);
        music.Update(UNKNOWN);
        Assert.IsNull(music.Playing);
        music.Update(null);
        Assert.IsNull(music.Playing);
        music.Update(CHASE);
        Assert.AreEqual(CHASE_ID, music.Playing);
    }

    [TestMethod]
    public void LyricTracksCoverTheOpeningMusicEventsWithMusicRecipes()
    {
        CollectionAssert.AreEquivalent(new[] { LyricMusic.OPENING_CHASE, LyricMusic.COMBAT_INTRO, LyricMusic.DISCOVERED_PATH }, LyricMusic.Tracks.Keys.ToArray());
        Assert.IsTrue(LyricMusic.Tracks.Values.All(id => id.StartsWith(LyricMusic.RECIPE_PREFIX, StringComparison.Ordinal)));
    }
}
