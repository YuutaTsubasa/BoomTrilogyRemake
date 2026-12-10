using Boom.Remake.Assets;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

public sealed partial class BundleMediaChecks
{
    [TestMethod]
    [DataRow("45", "1", true)]
    [DataRow("2e38", "1", false)]
    [DataRow("45", "1e20", false)]
    public void BundledRingDropsRejectUnsafeRanges(string angle, string reach, bool valid)
    {
        const string PICKUPS = "\"pickups\":", ANGLE = "RING_ANGLE", REACH = "RING_REACH";
        const string DAMAGE = """
            "damage":{"hazards":[],"fallBelow":-10,"graceTicks":2,"ringDrops":{
              "maximum":1,"speedRange":{"x":0,"y":0},"angleDegrees":{"x":0,"y":RING_ANGLE},
              "delayTicks":0,"lifetimeTicks":4,"collectOffset":{"x":0,"y":0},"reach":RING_REACH,"radius":0.1}},
            "pickups":
            """;
        var settings = DAMAGE.Replace(ANGLE, angle, StringComparison.Ordinal).Replace(REACH, reach, StringComparison.Ordinal);
        using var bundle = new LocalBundleReader(_Bundle(AUTHORED_STAGE.Replace(PICKUPS, settings, StringComparison.Ordinal)));
        if (!valid)
        {
            Assert.ThrowsExactly<InvalidDataException>(() => MenuCommands.LoadBundledStage(bundle, STAGE_ID));
            return;
        }

        Assert.IsNotNull(MenuCommands.LoadBundledStage(bundle, STAGE_ID).Damage?.RingDrops);
    }
}
