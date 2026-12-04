using System.Numerics;
using System.Runtime.InteropServices;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class LyricGeometryChecks
{
    private const string RIG_NODES = """
        "nodes":[{"mesh":0,"skin":0,"name":"example","extras":{"boomHeroRig":1}},
        {"name":"hip","extras":{"jointId":42,"localBind":[1,0,0,0,0,1,0,0,0,0,1,0,1,2,3,1],"inverseBindW":1}}],
        "skins":[{"joints":[1],"inverseBindMatrices":4}]
        """;
    private const string RIG_VIEWS = """
        "byteLength":6},{"buffer":0,"byteOffset":104,"byteLength":64},{"buffer":0,"byteOffset":168,"byteLength":24},{"buffer":0,"byteOffset":192,"byteLength":48}]
        """;
    private const string RIG_ACCESSORS = """
        "type":"SCALAR"},{"bufferView":4,"componentType":5126,"count":1,"type":"MAT4"},
        {"bufferView":5,"componentType":5123,"count":3,"type":"VEC4"},{"bufferView":6,"componentType":5126,"count":3,"type":"VEC4"}]
        """;
    private const string RIG_ATTRS = "\"TEXCOORD_0\":2,\"JOINTS_0\":5,\"WEIGHTS_0\":6";
    private const int TOTAL = 240, INVERSE_AT = 104, WEIGHTS_AT = 192, HIP = 42, ROOT = -1, VERTICES = 3;
    private const string ORIGINAL_NODES = "\"nodes\":[{\"mesh\":0}]", ORIGINAL_VIEWS = "\"byteLength\":6}]";
    private const string ORIGINAL_ACCESSORS = "\"type\":\"SCALAR\"}]", UV_ATTRIBUTE = "\"TEXCOORD_0\":2";
    private const string ORIGINAL_LENGTH = "\"byteLength\":102", RIG_LENGTH = "\"byteLength\":240";
    private const string MARKER = "\"boomHeroRig\":1", UNKNOWN = "\"boomHeroRig\":2", LEGACY = "\"legacy\":1";

    [TestMethod]
    public void RebuildsWeightedHeroWithOriginalJointIdentityAndBindTransforms()
    {
        var hero = LyricHeroAsset.Read(LEVEL, _RigFile(MARKER));
        Assert.IsNotNull(hero);
        var joint = hero.Bones.Single();
        Assert.AreEqual((uint)HIP, joint.Id);
        Assert.AreEqual(ROOT, joint.Parent);
        Assert.AreEqual(new Vector3(SECOND, THIRD, VERTICES), joint.LocalBind.Translation);
        Assert.AreEqual(Matrix4x4.Identity, joint.InverseBind);
        Assert.AreEqual(VERTICES, hero.Vertices.Length);
        Assert.AreEqual(Vector4.UnitX, hero.Vertices[FIRST].Weights);
        Assert.AreSame(hero.Parts[FIRST].Vertices, hero.Parts[SECOND].Vertices);
        Assert.IsNull(LyricHeroAsset.Read(LEVEL, _RigFile(LEGACY)));
    }

    [TestMethod]
    public void RejectsUnsupportedHeroRigVersionsAndBrokenWeights()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => LyricHeroAsset.Read(LEVEL, _RigFile(UNKNOWN)));
        Assert.ThrowsExactly<InvalidDataException>(() => LyricHeroAsset.Read(LEVEL, _RigFile(MARKER, true)));
    }

    private static byte[] _RigFile(string marker, bool broken = false)
    {
        var json = DOCUMENT.Replace(MESH, LEVEL, StringComparison.Ordinal)
            .Replace(ORIGINAL_NODES, RIG_NODES.Replace(MARKER, marker, StringComparison.Ordinal), StringComparison.Ordinal)
            .Replace(ORIGINAL_VIEWS, RIG_VIEWS, StringComparison.Ordinal).Replace(ORIGINAL_ACCESSORS, RIG_ACCESSORS, StringComparison.Ordinal)
            .Replace(UV_ATTRIBUTE, RIG_ATTRS, StringComparison.Ordinal).Replace(ORIGINAL_LENGTH, RIG_LENGTH, StringComparison.Ordinal);
        return _File(json, TOTAL, bytes =>
        {
            MemoryMarshal.Write(bytes.AsSpan(INVERSE_AT), Matrix4x4.Identity);
            var weights = MemoryMarshal.Cast<byte, Vector4>(bytes.AsSpan(WEIGHTS_AT));
            weights.Fill(broken ? Vector4.Zero : Vector4.UnitX);
        });
    }
}
