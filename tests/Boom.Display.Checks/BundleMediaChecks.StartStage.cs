using System.Text;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;

namespace Boom.Display.Checks;

public sealed partial class BundleMediaChecks
{
    private const int CRYSTAL_GAME = 1, LYRIC_GAME = 0;

    [TestMethod]
    [DataRow(CRYSTAL_GAME, true, false, true)]
    [DataRow(CRYSTAL_GAME, false, false, false)]
    [DataRow(LYRIC_GAME, true, false, false)]
    [DataRow(CRYSTAL_GAME, true, true, true)]
    [DataRow(CRYSTAL_GAME, true, false, true, MenuCommands.BEACH_STAGE)]
    public void MenuUsesTheBundledStartOnlyForTheCrystalFile(int game, bool bundled, bool useOverride, bool clears, string id = MenuCommands.CRYSTAL_START_STAGE)
    {
        const int FIRST_SLOT = 0, CHOSEN_SLOT = 1, PROGRESS = 2;
        const string TITLE = "Bundled start stage", SAVE_GAME = "crystal", INVALID = "{}";
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        var contents = useOverride ? INVALID : AUTHORED_STAGE;
        using var bundle = new LocalBundleReader(_Bundle(bundled ? contents : null, id));
        using var preview = new MemoryStream(Encoding.UTF8.GetBytes(AUTHORED_STAGE));
        PlanarStageDefinition? stage = useOverride ? PlanarStageDefinition.Read(preview) : null;
        using var window = new PlayWindow(TITLE, WIDTH, HEIGHT);
        var state = new TrilogyMenu(game, [FIRST_SLOT, CHOSEN_SLOT, FIRST_SLOT], MenuPage.Slots).Apply(MenuInput.Confirm, true);

        Assert.AreEqual(clears ? MenuPlayEnd.ReturnToFiles : MenuPlayEnd.Leave,
            MenuCommands.PlaySelection(window, bundle, _directory.FullName, state, stage));
        var chosen = new SaveSlotFiles(_directory.FullName, SAVE_GAME, CHOSEN_SLOT);
        Assert.AreEqual(clears ? PROGRESS : (int?)null, SaveCardProgress.Read(chosen)?.Percent);
        Assert.IsFalse(new SaveSlotFiles(_directory.FullName, SAVE_GAME, FIRST_SLOT).Occupied);
    }
}
