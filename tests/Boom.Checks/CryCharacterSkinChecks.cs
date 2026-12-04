using System.Buffers.Binary;
using System.Numerics;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CryCharacterSkinChecks
{
    private const int PREFIX = 32, BONE = 584, VERTEX = 64, BIND = 264, PARENT = 572, NAME = 312;
    private const int JOINT = 36, WEIGHTS = 44, FIRST = 0, ONE = 1, TWO = 2, THREE = 3, COLUMNS = 4;
    private const int WORD = sizeof(float), HALF = sizeof(ushort), ROOT = -1, JOINT_ID = 321, PART_ID = 654;
    private const float QUARTER = 0.25f, REST = 0.75f;
    private const string ROOT_NAME = "Root", TIP_NAME = "Tip";

    [TestMethod]
    public void ConvertsWorldBindsToParentSpaceAndRemapsRepeatedSkinVertices()
    {
        var (bones, vertices, map) = SkinFixture();
        var rig = CryCharacterSkin.Read(bones, vertices, map);
        var root = rig.Bones[FIRST];
        var tip = rig.Bones[ONE];
        Assert.AreEqual((uint)JOINT_ID, root.Id);
        Assert.AreEqual((uint)PART_ID, tip.Id);
        Assert.AreEqual(ROOT_NAME, root.Name);
        Assert.AreEqual(TIP_NAME, tip.Name);
        Assert.AreEqual(ROOT, root.Parent);
        Assert.AreEqual(FIRST, tip.Parent);
        Assert.AreEqual(new Vector3(ONE, FIRST, FIRST), tip.LocalBind.Translation);
        Assert.AreEqual(-Vector3.UnitX * TWO, tip.InverseBind.Translation);
        Assert.AreEqual(THREE, rig.Vertices.Length);
        Assert.AreEqual(rig.Vertices[FIRST], rig.Vertices[TWO]);
        Assert.AreEqual(new Vector4(QUARTER, REST, FIRST, FIRST), rig.Vertices[FIRST].Weights);
        Assert.AreEqual(ONE, rig.Vertices[FIRST].B);
        Assert.AreEqual(Vector4.UnitX, rig.Vertices[ONE].Weights);
    }

    [TestMethod]
    public void RejectsInvalidParentMapAndNonfiniteWeights()
    {
        var (bones, vertices, map) = SkinFixture();
        BinaryPrimitives.WriteUInt16BigEndian(map, TWO);
        Assert.ThrowsExactly<InvalidDataException>(() => CryCharacterSkin.Read(bones, vertices, map));
        BinaryPrimitives.WriteUInt16BigEndian(map, FIRST);
        BinaryPrimitives.WriteInt32BigEndian(bones.AsSpan(PREFIX + BONE + PARENT), -TWO);
        Assert.ThrowsExactly<InvalidDataException>(() => CryCharacterSkin.Read(bones, vertices, map));
        BinaryPrimitives.WriteInt32BigEndian(bones.AsSpan(PREFIX + BONE + PARENT), ROOT);
        BinaryPrimitives.WriteSingleBigEndian(vertices.AsSpan(PREFIX + WEIGHTS), float.NaN);
        Assert.ThrowsExactly<InvalidDataException>(() => CryCharacterSkin.Read(bones, vertices, map));
        Assert.ThrowsExactly<InvalidDataException>(() => CryCharacterSkin.Read(bones.AsMemory(ONE), vertices, map));
    }

    internal static (byte[], byte[], byte[]) SkinFixture()
    {
        var bones = new byte[PREFIX + TWO * BONE];
        var vertices = new byte[PREFIX + TWO * VERTEX];
        var map = new byte[THREE * HALF];
        BoneAt(FIRST, JOINT_ID, FIRST, ROOT_NAME, ONE);
        BoneAt(ONE, PART_ID, ROOT, TIP_NAME, TWO);
        BinaryPrimitives.WriteSingleBigEndian(vertices.AsSpan(PREFIX + WEIGHTS), ONE);
        BinaryPrimitives.WriteUInt16BigEndian(vertices.AsSpan(PREFIX + VERTEX + JOINT + HALF), ONE);
        BinaryPrimitives.WriteSingleBigEndian(vertices.AsSpan(PREFIX + VERTEX + WEIGHTS), QUARTER);
        BinaryPrimitives.WriteSingleBigEndian(vertices.AsSpan(PREFIX + VERTEX + WEIGHTS + WORD), REST);
        BinaryPrimitives.WriteUInt16BigEndian(map, ONE);
        BinaryPrimitives.WriteUInt16BigEndian(map.AsSpan(TWO * HALF), ONE);
        return (bones, vertices, map);

        void BoneAt(int index, int id, int parent, string name, float x)
        {
            var start = PREFIX + index * BONE;
            BinaryPrimitives.WriteInt32BigEndian(bones.AsSpan(start), id);
            BinaryPrimitives.WriteInt32BigEndian(bones.AsSpan(start + PARENT), parent);
            System.Text.Encoding.UTF8.GetBytes(name).CopyTo(bones, start + NAME);
            Array.ForEach(Enumerable.Range(FIRST, THREE).ToArray(), row =>
                BinaryPrimitives.WriteSingleBigEndian(bones.AsSpan(start + BIND + (row * COLUMNS + row) * WORD), ONE));
            BinaryPrimitives.WriteSingleBigEndian(bones.AsSpan(start + BIND + THREE * WORD), x);
        }
    }
}
