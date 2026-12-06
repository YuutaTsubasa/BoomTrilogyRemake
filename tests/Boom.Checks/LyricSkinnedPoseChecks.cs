using System.Numerics;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LyricSkinnedPoseChecks
{
    private const uint ROOT_ID = 1, HAND_ID = 2;
    private const int NO_PARENT = -1, ROOT = 0, HAND = 1, FIRST = 0;
    private const float RATE = 30f, FRAMES = 10f, HALF = .5f, STRIDE = 5f, TOLERANCE = 1e-5f;
    private const string RUN = "run", RUN_PATH = "animations/sonic/run.caf", MISSING = "idle";

    [TestMethod]
    public void ClipsMoveSkinnedVerticesKeepTheRootInPlaceAndLoopOrClamp()
    {
        var pose = new LyricSkinnedPose(_Rig());
        Assert.IsTrue(pose.Has(RUN));
        Assert.IsFalse(pose.Has(MISSING));
        Assert.AreEqual(FRAMES / RATE, pose.Seconds(RUN));

        var bind = pose.Pose(MISSING, FRAMES);
        CollectionAssert.AreEqual(new[] { Vector3.UnitZ }, bind.Positions);
        CollectionAssert.AreEqual(new[] { Vector3.UnitY }, bind.Normals);

        var middle = FRAMES * HALF / RATE;
        _Near(new Vector3(HALF, FIRST, FIRST) + Vector3.UnitZ, pose.Pose(RUN, middle).Positions.Single());
        _Near(new Vector3(HALF, FIRST, FIRST) + Vector3.UnitZ, pose.Pose(RUN, middle + FRAMES / RATE).Positions.Single());
        _Near(Vector3.UnitX + Vector3.UnitZ, pose.Pose(RUN, middle + FRAMES / RATE, loop: false).Positions.Single());
        _Near(Vector3.UnitY, pose.Pose(RUN, middle).Normals.Single());
    }

    [TestMethod]
    public void RigWithoutAMatchingMeshIsRejected()
    {
        var rig = _Rig();
        var broken = new LyricHeroAsset(rig.Bones, [rig.Vertices[FIRST], rig.Vertices[FIRST]], rig.Parts);
        Assert.ThrowsExactly<InvalidDataException>(() => new LyricSkinnedPose(broken));
    }

    private static void _Near(Vector3 expected, Vector3 actual) => Assert.IsLessThan(TOLERANCE, Vector3.Distance(expected, actual), actual.ToString());

    private static LyricHeroAsset _Rig()
    {
        Bone[] bones = [new(ROOT_ID, nameof(ROOT), NO_PARENT, Matrix4x4.Identity, Matrix4x4.Identity),
            new(HAND_ID, nameof(HAND), ROOT, Matrix4x4.CreateTranslation(Vector3.UnitZ), Matrix4x4.CreateTranslation(-Vector3.UnitZ))];
        VertexSkin[] skin = [new(HAND, HAND, HAND, HAND, Vector4.UnitX)];
        var part = new CryPart(RUN, FIRST, [Vector3.UnitZ], [Vector3.UnitY], [Vector2.Zero], [FIRST, FIRST, FIRST], Surface: null, DiffuseImage: null);
        float[] keys = [FIRST, FRAMES];
        var tracks = new Dictionary<uint, JointTracks>
        {
            [ROOT_ID] = new(new KeyTrack(keys, [Vector4.Zero, Vector4.UnitX * STRIDE]), null),
            [HAND_ID] = new(new KeyTrack(keys, [Vector4.UnitZ, Vector4.UnitX + Vector4.UnitZ]), null)
        };
        var clip = new CryClip(RUN_PATH, RATE, FIRST, (int)FRAMES, new(() => new PoseClip(HAND_ID, FRAMES, tracks)));
        return new LyricHeroAsset(bones, skin, [part]) { Clips = [clip] };
    }
}
