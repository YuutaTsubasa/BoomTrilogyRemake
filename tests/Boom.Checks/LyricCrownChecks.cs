using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Assets;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LyricCrownChecks
{
    [TestMethod]
    [DataRow("BRBCrown", "<Properties s_stat='test-crown'/>", "test-crown")]
    [DataRow("BRBCrown", "<Properties b_collectible='1' s_stat='test-crown'/>", "test-crown")]
    [DataRow("BRBCrown", "<Properties b_collectible='0' s_stat='test-crown'/>", null)]
    [DataRow("BRBCrown", "<Properties/>", null)]
    [DataRow("BRBRing", "<Properties s_stat='test-crown'/>", null)]
    public void ReadsEnabledCrownStats(string kind, string properties, string? expected)
    {
        const string ENTITY = "Entity";
        Assert.AreEqual(expected, LyricCrownStat.Read(kind, new XElement(ENTITY, XElement.Parse(properties))));
    }

    [TestMethod]
    [DataRow(1f, 0f, 2f, true)]
    [DataRow(0f, 0f, 3f, true)]
    [DataRow(0f, 0f, -1f, true)]
    [DataRow(1f, 0f, 3f, false)]
    [DataRow(0f, 1.01f, 1f, false)]
    public void UsesRoundedEndsAndTheWorldPosition(float x, float y, float z, bool expected)
    {
        const float HEIGHT = 2, RADIUS = 1, X = 20, Y = 30, Z = 40;
        var feet = new Vector3(X, Y, Z);
        Assert.AreEqual(expected, new LyricCrownPickup(HEIGHT, RADIUS).Touches(feet, feet + new Vector3(x, y, z)));
    }
}
