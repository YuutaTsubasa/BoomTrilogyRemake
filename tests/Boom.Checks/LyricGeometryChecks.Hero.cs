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

    private const string MOTION = MARKER + ",\"boomMotionLibrary\":1";
    private const string MOTION_VIEWS = ",{\"buffer\":0,\"byteOffset\":240,\"byteLength\":12},{\"buffer\":0,\"byteOffset\":252,\"byteLength\":36}]";
    private const string MOTION_ACCESSORS = ",{\"bufferView\":7,\"componentType\":5126,\"count\":3,\"type\":\"SCALAR\"},{\"bufferView\":8,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}]";
    private const string MOTION_LENGTH = "\"byteLength\":288", CLIP_PATH = "sonic/actions/run.caf";
    private const string ANIMATION = """
        ,"animations":[{"name":"run","extras":{"boomClip":{"path":"sonic/actions/run.caf","rate":2,"start":10,"end":12}},
        "channels":[{"target":{"node":1,"path":"translation"},"sampler":0}],
        "samplers":[{"input":7,"output":8,"interpolation":"LINEAR","extras":{"boomKeys":2}}]}]
        """;
    private const char ARRAY_END = ']', OBJECT_END = '}';
    private const string DOCUMENT_END = "}";
    private const int MOTION_TOTAL = 288, VALUES_AT = 252, FIRST_FRAME = 10, LAST_FRAME = 12;
    private const float HALF_SECOND = 0.5f, OFF_GRID = 0.4f;

    [TestMethod]
    public void RestoresOriginalKeyRangeAndOmitsTheGltfHoldKey()
    {
        var hero = LyricHeroAsset.Read(LEVEL, _RigFile(MOTION, motion: true));
        var clip = hero!.Clips!.Single();
        Assert.AreEqual(CLIP_PATH, clip.Path);
        Assert.AreEqual(FIRST_FRAME, clip.Start);
        Assert.AreEqual(LAST_FRAME, clip.End);
        Assert.IsFalse(clip.Pose.IsValueCreated);
        var track = clip.Pose.Value.Tracks[HIP].Translation!;
        CollectionAssert.AreEqual(new float[] { FIRST, SECOND }, track.Frames);
        CollectionAssert.AreEqual(new[] { Vector4.Zero, Vector4.UnitX }, track.Values);
        Assert.AreEqual(Vector4.UnitX * HALF_SECOND, track.Sample(HALF_SECOND, false));
        Assert.IsNull(LyricHeroAsset.Read(LEVEL, _RigFile(MARKER))!.Clips);
    }

    [TestMethod]
    public void RejectsOffGridKeyWhenTheClipIsSampled()
    {
        var hero = LyricHeroAsset.Read(LEVEL, _RigFile(MOTION, motion: true, middle: OFF_GRID));
        Assert.ThrowsExactly<InvalidDataException>(() => _ = hero!.Clips!.Single().Pose.Value);
    }

    [TestMethod]
    public void SharesPartyDataWithinOneGameAndKeepsIndependentLibrariesIsolated()
    {
        const string SONIC = "Sonic", SONIC_ID = "rol.model.sonic", TAILS_ID = "rol.model.tails";
        const string SONIC_MODEL = "objects/characters/1_heroes/sonic/sonic.chr";
        const string TAILS_MODEL = "objects/characters/1_heroes/tails/tails.chr", ENEMY = "objects/characters/enemy.chr";
        var calls = new List<string>();
        var content = _RigFile(MOTION, motion: true, name: SONIC);
        var party = new LyricPartyAssets(Read);
        Assert.IsNull(party.Find(ENEMY));
        Assert.IsEmpty(calls);
        var sonic = party.Find(SONIC_MODEL);
        Assert.IsNotNull(sonic);
        Assert.AreSame(sonic, party.Find(SONIC_MODEL.ToUpperInvariant()));
        Assert.IsNull(party.Find(TAILS_MODEL));
        Assert.IsNull(party.Find(TAILS_MODEL));
        var separate = new LyricPartyAssets(Read);
        Assert.AreNotSame(sonic, separate.Find(SONIC_MODEL));
        CollectionAssert.AreEqual(new[] { SONIC_ID, TAILS_ID, SONIC_ID }, calls);

        byte[]? Read(string id)
        {
            calls.Add(id);
            return id == SONIC_ID ? content : null;
        }
    }

    private static byte[] _RigFile(string marker, bool broken = false, bool motion = false, float middle = HALF_SECOND, string name = LEVEL)
    {
        var json = DOCUMENT.Replace(MESH, LEVEL, StringComparison.Ordinal)
            .Replace(ORIGINAL_NODES, RIG_NODES.Replace(MARKER, marker, StringComparison.Ordinal), StringComparison.Ordinal)
            .Replace(ORIGINAL_VIEWS, RIG_VIEWS, StringComparison.Ordinal).Replace(ORIGINAL_ACCESSORS, RIG_ACCESSORS, StringComparison.Ordinal)
            .Replace(UV_ATTRIBUTE, RIG_ATTRS, StringComparison.Ordinal).Replace(ORIGINAL_LENGTH, RIG_LENGTH, StringComparison.Ordinal);
        if (motion)
            json = json.Replace(RIG_VIEWS, RIG_VIEWS.TrimEnd(ARRAY_END) + MOTION_VIEWS, StringComparison.Ordinal)
                .Replace(RIG_ACCESSORS, RIG_ACCESSORS.TrimEnd(ARRAY_END) + MOTION_ACCESSORS, StringComparison.Ordinal)
                .Replace(RIG_LENGTH, MOTION_LENGTH, StringComparison.Ordinal).TrimEnd(OBJECT_END) + ANIMATION + DOCUMENT_END;
        return _File(json.Replace(LEVEL, name, StringComparison.Ordinal), motion ? MOTION_TOTAL : TOTAL, bytes =>
        {
            MemoryMarshal.Write(bytes.AsSpan(INVERSE_AT), Matrix4x4.Identity);
            var weights = MemoryMarshal.Cast<byte, Vector4>(bytes.AsSpan(WEIGHTS_AT, TOTAL - WEIGHTS_AT));
            weights.Fill(broken ? Vector4.Zero : Vector4.UnitX);
            if (motion)
            {
                float[] times = [FIRST, middle, SECOND];
                times.CopyTo(MemoryMarshal.Cast<byte, float>(bytes.AsSpan(TOTAL)));
                Vector3[] values = [Vector3.Zero, Vector3.UnitX, Vector3.UnitX];
                values.CopyTo(MemoryMarshal.Cast<byte, Vector3>(bytes.AsSpan(VALUES_AT)));
            }
        });
    }
}
