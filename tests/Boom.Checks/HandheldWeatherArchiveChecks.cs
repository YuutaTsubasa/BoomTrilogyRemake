using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldWeatherArchiveChecks
{
    private const string XML = "584d4c42040000004e3344535c0000000100000018000000444e9a9800000000000000000000020000000000300000008b7224004000000063aa11294c000000fd1c24004d697374000000001bd3ef87576561746865725175616400";
    private const string TAG_TABLE = "00D745388F000000000100000004000800000000000000000000000000A0D4AA7F00000000";
    private const string EFFECT = "Mist", MODEL = "WeatherQuad", OTHER = "Dry", FILE = "Scripts\\UI\\3D\\Gameplay\\Effects\\FogLayer2_Entities.xmb";
    private const string FORM = "FORM", PROFILE = "PROF", VOLUME = "VOLB", HEADER = "VOLH", TAG = "TAG2";
    private const string INSTANCE = "VINS", PLACEMENT = "VINH", ENTITY = "EPFF", ENTITY_HEADER = "EPFH", DOCUMENT = "EPFD";
    private const int SIZE = 4, CHUNK_HEADER = 8, START = 0, PATH = 1, PATH_BYTES = 65, ID = 1, MIN = 77, MAX = 89;
    private const int RIGHT = 2, FORWARD = 14, POSITION = 26, SCALE = 38, FLAGS = 50, DEFINITION = 58, VECTOR = 12;
    private const int SECOND = sizeof(float), THIRD = SECOND + SECOND;
    private const uint REGION = 17, PLACED = 1, TEMPLATE = 0;
    private const float CENTER_X = 15f, CENTER_Y = 5f, WIDTH = 2f, OUTSIDE = 3f;
    private static readonly Vector3 CENTER = new(CENTER_X, CENTER_Y, WIDTH);
    private static readonly Vector3 STRETCH = new(WIDTH, WIDTH, WIDTH);

    [TestMethod]
    public void ResolvesThePlacedTriggerThroughItsEmbeddedWeatherEntity()
    {
        var bytes = _File(true, false);
        using var source = new MemoryStream(bytes);
        var zone = HandheldWeatherArchive.Read(source, source.Length, EFFECT).Single();
        Assert.AreEqual(EFFECT, zone.Effect);
        Assert.AreEqual(MODEL, zone.Model);
        Assert.IsTrue(zone.Volume.Contains(CENTER + Vector3.UnitZ * WIDTH * WIDTH));
        Assert.IsFalse(zone.Volume.Contains(CENTER + Vector3.UnitX * OUTSIDE));
        source.Position = START;
        Assert.IsEmpty(HandheldWeatherArchive.Read(source, source.Length, OTHER));
    }

    [TestMethod]
    public void RejectsMissingOrAmbiguousModelBindingsAndSingularPlacements()
    {
        Invalid(_File(false, false));
        Invalid(_File(true, true));
        Invalid(_File(true, false, duplicateEntity: true));
        static void Invalid(byte[] bytes)
        {
            using var source = new MemoryStream(bytes);
            Assert.ThrowsExactly<InvalidDataException>(() => HandheldWeatherArchive.Read(source, source.Length, EFFECT));
        }
    }

    private static byte[] _File(bool includeEntity, bool singular, bool duplicateEntity = false)
    {
        var body = new byte[MAX + VECTOR];
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(ID), REGION);
        _Vector(body, MIN, -Vector3.One);
        _Vector(body, MAX, Vector3.One + Vector3.UnitX);
        byte[] marked = [.. Convert.FromHexString(TAG_TABLE), .. Encoding.ASCII.GetBytes(EFFECT), byte.MinValue];
        var tag = _Chunk(VOLUME, [.. _Chunk(HEADER, body), .. _Chunk(TAG, marked)]);
        var path = new byte[PATH_BYTES];
        Encoding.ASCII.GetBytes(FILE, path.AsSpan(PATH));
        var entity = includeEntity ? _Chunk(ENTITY, [.. _Chunk(ENTITY_HEADER, path), .. _Chunk(DOCUMENT, Convert.FromHexString(XML))]) : [];
        var duplicate = duplicateEntity ? entity : [];
        return _Chunk(FORM, _Chunk(PROFILE, [.. Placement(TEMPLATE), .. tag, .. entity, .. duplicate, .. Placement(PLACED)]));

        byte[] Placement(uint flags)
        {
            var data = new byte[DEFINITION + SIZE];
            _Vector(data, RIGHT, Vector3.UnitZ);
            _Vector(data, FORWARD, -Vector3.UnitX);
            _Vector(data, POSITION, CENTER);
            _Vector(data, SCALE, singular ? Vector3.Zero : STRETCH);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(FLAGS), flags);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(DEFINITION), REGION);
            return _Chunk(INSTANCE, _Chunk(PLACEMENT, data));
        }
    }

    private static void _Vector(byte[] data, int at, Vector3 v)
    {
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(at), v.X);
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(at + SECOND), v.Y);
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(at + THIRD), v.Z);
    }

    private static byte[] _Chunk(string tag, byte[] data)
    {
        var bytes = new byte[CHUNK_HEADER + data.Length];
        Encoding.ASCII.GetBytes(tag, bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(SIZE), SIZE + data.Length);
        data.CopyTo(bytes, CHUNK_HEADER);
        return bytes;
    }
}
