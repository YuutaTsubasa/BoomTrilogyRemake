using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldModelAttachmentChecks
{
    private const uint SPAWN = 0x38b9625a, ATTACH = 0x37e1f1c4, OTHER = 0x86c1cdd0;
    private const uint MODEL = 0x000107e5, ACTOR = 0x8a93973f, PARENT = 0x93116591, JOINT = 0x00255bf3;
    private const string OWNER = "This", SHELL = "shell", ICON = "icon", GLOW = "glow", SOCKET = "display";
    private const string CASE_MESH = "case-model", RING = "ring-model", LIGHT = "glow-model";

    [TestMethod]
    public void ResolvesTheShellAndTwoSeparateActorsSharingItsDisplaySocket()
    {
        var parts = HandheldModelAttachment.ReadFrame([
            _Spawn(SHELL, CASE_MESH), _Attach(SHELL, OWNER), _Spawn(ICON, RING), _Attach(ICON, OWNER, SOCKET),
            _Spawn(GLOW, LIGHT), _Attach(GLOW, OWNER, SOCKET), new(OTHER, [], [])
        ]);
        CollectionAssert.AreEqual(new HandheldModelAttachment[]
        {
            new(SHELL, CASE_MESH, OWNER, null), new(ICON, RING, OWNER, SOCKET), new(GLOW, LIGHT, OWNER, SOCKET)
        }, parts.ToArray());
    }

    [TestMethod]
    public void RebindingUsesTheCurrentModelAndLastParent()
    {
        var parts = HandheldModelAttachment.ReadFrame([
            _Spawn(ICON, CASE_MESH), _Attach(ICON, OWNER), _Spawn(ICON, RING),
            _Attach(ICON, OWNER, SOCKET), _Spawn(GLOW, LIGHT), _Attach(GLOW, OWNER, SOCKET), _Attach(ICON, SHELL, SOCKET)
        ]);
        CollectionAssert.AreEqual(new HandheldModelAttachment[] { new(GLOW, LIGHT, OWNER, SOCKET), new(ICON, RING, SHELL, SOCKET) }, parts.ToArray());
        Assert.IsEmpty(HandheldModelAttachment.ReadFrame([_Spawn(ICON, RING), _Attach(ICON, OWNER), _Spawn(ICON, LIGHT)]));
    }

    [TestMethod]
    public void CommandsFromOtherFramesOrUnselectedBranchesDoNotSupplyAnActor()
    {
        Assert.IsEmpty(HandheldModelAttachment.ReadFrame([_Attach(ICON, OWNER), _Spawn(ICON, LIGHT)]));
        Assert.IsEmpty(HandheldModelAttachment.ReadFrame([new(OTHER, [], [_Spawn(ICON, RING)]), _Attach(ICON, OWNER)]));
    }

    [TestMethod]
    public void MissingResourceAndMissingParentFailTheImport()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldModelAttachment.ReadFrame([new(SPAWN, [_Field(ACTOR, SHELL)], [])]));
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldModelAttachment.ReadFrame([_Spawn(SHELL, CASE_MESH), new(ATTACH, [_Field(ACTOR, SHELL)], [])]));
    }

    private static HandheldScriptAttribute _Field(uint key, string text) => new(key, [], text);
    private static HandheldScriptNode _Spawn(string actor, string model) => new(SPAWN, [_Field(ACTOR, actor), _Field(MODEL, model)], []);
    private static HandheldScriptNode _Attach(string actor, string parent, string? joint = null) => new(ATTACH,
        joint == null ? [_Field(ACTOR, actor), _Field(PARENT, parent)] : [_Field(ACTOR, actor), _Field(PARENT, parent), _Field(JOINT, joint)], []);
}
