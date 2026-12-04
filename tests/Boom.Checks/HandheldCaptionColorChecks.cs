using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldCaptionColorChecks
{
    private const int START = 0, END = 1500;
    private const uint VAR = 0, RGB = 0x123456;
    private const byte RED = 0x12, GREEN = 0x34, BLUE = 0x56;
    private const string ACTOR = "TestActor", OTHER = "Other", LABEL = "line", PREFIX = "Movie.SubtitleColor.", NAME = "Name", VALUE = "Value";
    private static readonly MovieCaption CUE = new(START, END, ACTOR, LABEL);

    [TestMethod]
    public void UsesTheNativeActorColorFromADescendantVariable()
    {
        var root = new HandheldScriptNode(VAR, [], [_Variable(ACTOR)]);
        Assert.AreEqual(CUE with { ColorRgb = RGB }, HandheldCaptionColors.Apply([CUE], [root]).Single());
    }

    [TestMethod]
    public void RejectsMissingOrAmbiguousSpeakerColors()
    {
        var actor = _Variable(ACTOR);
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldCaptionColors.Apply([CUE], [_Variable(OTHER)]));
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldCaptionColors.Apply([CUE], [actor, actor]));
    }

    private static HandheldScriptNode _Variable(string speaker) => new(VAR,
        [new(HandheldNameHash.Compute(NAME), [], PREFIX + speaker), new(HandheldNameHash.Compute(VALUE), [RED, GREEN, BLUE, byte.MaxValue], null)], []);
}
