using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Boom.Remake.Assets.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class DbaLibraryChecks
{
    private const int WORD = sizeof(int), HALF = sizeof(ushort);
    private const int ZERO = 0, ONE = 1, TWO = 2, FOUR = 4, START = 41, END = 43, RATE = 32;
    private const int TIME16 = 1, TIME8 = 2, BITSET = 6, VEC3 = 2, QUAT48 = 5, QUAT64 = 8;
    private const int TIME_FORMATS = 7, VALUE_FORMATS = 9, MAX = int.MaxValue, STRIDE = 12, MOTION_TAIL = 108;
    private const int VERSION_FIELD = 28, LENGTH_FIELD = 40, CHUNK_HEADER = 16, LIBRARY_VERSION = 0x905, JOINT = 37;
    private const string HEADER = "43727954656B0000000000000000000014000000010000000D00CCCC050900002C0000000100000000000000";
    private const string PATH = "hero/test.caf", TIME_BYTES = "292B", TIME_SHORTS = "0029002B", TIME_BITS = "0029002B00020005";
    private const string SMALL_QUAT = "40002000D000", LARGE_QUAT = "00100000E0000200";
    private const float TOLERANCE = 0.0001f;

    [TestMethod]
    [DataRow(TIME16, QUAT48)]
    [DataRow(TIME8, QUAT64)]
    [DataRow(BITSET, QUAT48)]
    public void ReadsSourceFramesAndPackedJointTracks(int time, int rotation)
    {
        var db = new DbaLibrary(_Build(time, rotation));
        var clip = db.Clips.Single();
        Assert.AreEqual((PATH, START, END, (float)RATE), (clip.Path, clip.Start, clip.End, clip.Rate));
        Assert.IsFalse(clip.Pose.IsValueCreated);
        var pose = clip.Pose.Value;
        Assert.AreEqual((float)TWO, pose.Frames);
        var tracks = pose.Tracks[JOINT];
        CollectionAssert.AreEqual(new float[] { ZERO, TWO }, tracks.Translation!.Value.Frames);
        CollectionAssert.AreEqual(new Vector4[] { Vector4.UnitX, Vector4.UnitY }, tracks.Translation!.Value.Values);
        CollectionAssert.AreEqual(tracks.Translation!.Value.Frames, tracks.Rotation!.Value.Frames);
        Assert.IsTrue(tracks.Rotation!.Value.Values.All(q => Vector4.Distance(q, Vector4.UnitW) < TOLERANCE));
        Assert.IsNull(tracks.Scale);
    }

    [TestMethod]
    public void RejectsOffsetsOutsideTrackStorageBeforeReadingClipMetadataAsKeys()
    {
        var clip = new DbaLibrary(_Build(TIME8, QUAT48, MAX)).Clips.Single();
        Assert.ThrowsExactly<InvalidDataException>(() => _ = clip.Pose.Value);
    }

    [TestMethod]
    public void RejectsUnrecognizedControllerAndTruncatedClips()
    {
        var bytes = _Build(TIME8, QUAT48);
        Assert.ThrowsExactly<InvalidDataException>(() => new DbaLibrary(bytes.AsMemory(ZERO, bytes.Length - ONE)));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(VERSION_FIELD), LIBRARY_VERSION + ONE);
        Assert.ThrowsExactly<InvalidDataException>(() => new DbaLibrary(bytes));
    }

    internal static byte[] BindClip(int joint, int end) => _Build(TIME8, QUAT48, joint: joint, end: end);

    private static byte[] _Build(int time, int rotation, int? positionOffset = null, int joint = JOINT, int end = END)
    {
        using var stream = new MemoryStream();
        var header = Convert.FromHexString(HEADER);
        stream.Write(header);
        stream.Write(new byte[CHUNK_HEADER]);
        Int(ONE); Int(ONE); Int(ONE); Int(ONE);
        var origin = stream.Position;
        var timeBytes = Convert.FromHexString(time switch { TIME16 => TIME_SHORTS, TIME8 => TIME_BYTES, _ => TIME_BITS });
        var quat = Convert.FromHexString(rotation == QUAT48 ? SMALL_QUAT : LARGE_QUAT);
        Table(time == BITSET ? FOUR : TWO, TIME_FORMATS, time);
        Table(TWO, VALUE_FORMATS, VEC3);
        Table(TWO, VALUE_FORMATS, rotation);
        Int(ZERO); Int(positionOffset ?? timeBytes.Length); Int(timeBytes.Length + TWO * STRIDE);
        Int(timeBytes.Length + TWO * (STRIDE + quat.Length));
        stream.Write(new byte[(FOUR - (stream.Position - origin) % FOUR) % FOUR]);
        stream.Write(timeBytes);
        Float(ONE); Float(ZERO); Float(ZERO);
        Float(ZERO); Float(ONE); Float(ZERO);
        stream.Write(quat); stream.Write(quat);
        Short(PATH.Length); stream.Write(Encoding.UTF8.GetBytes(PATH));
        Int(ZERO); Int(ZERO); Int(ONE); Float((float)ONE / RATE); Int(START); Int(end);
        stream.Write(new byte[MOTION_TAIL]);
        Short(ZERO); Short(ONE); Int(joint); Int(ZERO); Int(ZERO); Int(ZERO); Int(ZERO);
        var data = stream.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(LENGTH_FIELD), data.Length - header.Length);
        return data;

        void Table(int keys, int formats, int selected)
        {
            Short(keys);
            Array.ForEach(Enumerable.Range(ZERO, formats).ToArray(), i => Int(i == selected ? ONE : ZERO));
        }

        void Int(int n)
        {
            Span<byte> bytes = stackalloc byte[WORD];
            BinaryPrimitives.WriteInt32BigEndian(bytes, n);
            stream.Write(bytes);
        }

        void Short(int n)
        {
            Span<byte> bytes = stackalloc byte[HALF];
            BinaryPrimitives.WriteUInt16BigEndian(bytes, (ushort)n);
            stream.Write(bytes);
        }

        void Float(float n) => Int(BitConverter.SingleToInt32Bits(n));
    }
}
