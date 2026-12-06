using Boom.Remake.Player.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class LyricTipsChecks
{
    private const string ID = "a8526f52", OTHER = "d8389bdd", MISSING = "00000000";
    private const string USE = "Use $inputRoadMove to Evade Left and Right.", JUMP = "Press $inputRoadJump to Jump.";
    private const string PAD_USE = "Use Left Stick to Evade Left and Right.", KEY_USE = "Use A / D to Evade Left and Right.";
    private const string PAD_JUMP = "Press A to Jump.", KEY_JUMP = "Press Space to Jump.";

    [TestMethod]
    public void TokensNameTheControlsOfTheActiveDevice()
    {
        var tips = new LyricTips(new Dictionary<string, string> { [ID] = USE, [OTHER] = JUMP });
        Assert.AreEqual(PAD_USE, tips.Text(ID, gamepad: true));
        Assert.AreEqual(KEY_USE, tips.Text(ID, gamepad: false));
        Assert.AreEqual(PAD_JUMP, tips.Text(OTHER, gamepad: true));
        Assert.AreEqual(KEY_JUMP, tips.Text(OTHER, gamepad: false));
        Assert.IsNull(tips.Text(MISSING, gamepad: true));
        Assert.IsNull(tips.Text(null, gamepad: true));
    }

    [TestMethod]
    public void TheBundledTableIsReadAndAMissingTableGivesNoTips()
    {
        const string TABLE = $$"""{"{{ID}}":"{{USE}}"}""";
        var tips = LyricTips.Read(id => id == LyricTips.ASSET_ID ? System.Text.Encoding.UTF8.GetBytes(TABLE) : null);
        Assert.AreEqual(KEY_USE, tips!.Text(ID, gamepad: false));
        Assert.IsNull(LyricTips.Read(_ => null));
    }
}
