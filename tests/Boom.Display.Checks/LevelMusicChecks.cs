using Boom.Remake.Assets;
using Boom.Remake.Player;
using Boom.Remake.Player.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class LevelMusicChecks
{
    private const string CHASE = "chase-event", FIGHT = "fight-event", UNKNOWN = "other-event", CHASE_ID = "rol.music.chase", FIGHT_ID = "rol.music.fight";
    private const string NO_DEVICE = "No audio device.";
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
        var firstQueue = music.QueuedFrames;
        Assert.IsGreaterThan(FRAMES, firstQueue);
        music.Update(CHASE);
        Assert.AreEqual(CHASE_ID, music.Playing);
        Assert.IsGreaterThanOrEqualTo(firstQueue, music.QueuedFrames);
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
    public void MissingAudioDeviceSilencesTheMusicButBrokenTracksStillFail()
    {
        using var output = new MemoryStream();
        PcmWaveWriter.Write(output, RATE, CHANNELS, new short[FRAMES], new SampleLoop(LOOP_START, FRAMES - CHANNELS));
        var wave = output.ToArray();
        var tracks = new Dictionary<string, string> { [CHASE] = CHASE_ID, [FIGHT] = FIGHT_ID };
        using var music = new LevelMusic(id => id == CHASE_ID ? wave : [], tracks, pcm => pcm.Channels == CHANNELS ? throw new IOException(NO_DEVICE) : throw new InvalidDataException(NO_DEVICE));

        music.Update(CHASE);
        Assert.IsNull(music.Playing);
        Assert.AreEqual(NO_DEVICE, music.DeviceError);
        music.Update(CHASE);
        Assert.IsNull(music.Playing);
        Assert.ThrowsExactly<InvalidDataException>(() => music.Update(FIGHT));
    }

    [TestMethod]
    public void LyricTracksCoverTheOpeningMusicEventsWithMusicRecipes()
    {
        CollectionAssert.AreEquivalent(new[] { LyricMusic.OPENING_CHASE, LyricMusic.COMBAT_INTRO, LyricMusic.DISCOVERED_PATH }, LyricMusic.Tracks.Keys.ToArray());
        Assert.IsTrue(LyricMusic.Tracks.Values.All(id => id.StartsWith(LyricMusic.RECIPE_PREFIX, StringComparison.Ordinal)));
    }
}
