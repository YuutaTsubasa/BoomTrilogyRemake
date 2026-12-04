using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;

namespace Boom.Display.Checks;

[TestClass]
public sealed class CrystalTitleFrameChecks
{
    [TestMethod]
    [DataRow(400f, 280f, -56f, -34f, 512f, 256f)]
    [DataRow(960f, 540f, -53.33333f, -70.83333f, 1066.66667f, 533.33333f)]
    public void KeepsThePaddedLogoAtTheReferenceScale(float width, float height, float x, float y, float w, float h)
    {
        const float FOOTER = 40, LOGO_ASPECT = 2, PRECISION = .001f, OFFSET_X = 12, OFFSET_Y = 17;
        var panel = new SDL_FRect { x = OFFSET_X, y = OFFSET_Y, w = width, h = height };
        var frame = CrystalTitleFrame.Logo(panel, FOOTER, LOGO_ASPECT);
        Assert.AreEqual(OFFSET_X + x, frame.x, PRECISION);
        Assert.AreEqual(OFFSET_Y + y, frame.y, PRECISION);
        Assert.AreEqual(w, frame.w, PRECISION);
        Assert.AreEqual(h, frame.h, PRECISION);
    }
}
