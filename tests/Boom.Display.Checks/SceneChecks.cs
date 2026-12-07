using System.Buffers.Binary;
using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Display.Scene;
using Boom.Remake.Images;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static SDL.SDL3;

namespace Boom.Display.Checks;

[TestClass]
public sealed class SceneChecks
{
    private const int MAGIC = 0x20534444, HEADER = 128, HEADER_SIZE = 124, SIZE_AT = 4, HEIGHT_AT = 12, WIDTH_AT = 16, MIPS_AT = 28, FOURCC_AT = 84;
    private const int DXT1 = 0x31545844, DXT5 = 0x35545844, SMALL_BLOCK = 8, LARGE_BLOCK = 16, BLOCK = 4, TWO_BLOCKS = 8, THREE_MIPS = 3, ONE_MIP = 1;
    private const int FIRST = 0, SECOND = 1, THIRD = 2, FOURTH = 3, RGBA = 4, FAR_TEXTURE = 1, TOLERANCE = 2;
    private const ushort RED_565 = 0xF800, GREEN_565 = 0x07E0;
    private const uint SIDE = 16;
    private const float NEAR_DEPTH = 0f, FAR_DEPTH = 5f, EDGE = 20f, CAMERA = 10f, FIELD = MathF.PI / 3f, CLIP_NEAR = .25f, CLIP_FAR = 100f, FOG = 1000f;
    private const string RED = "art/red.dds", GREEN = "art/green.dds", NO_VULKAN = "Set BOOM_VULKAN_TEST_VIDEO when a Vulkan driver is available for SDL GPU.";
    private const string VULKAN = "BOOM_VULKAN_TEST_VIDEO", SEPARATOR = ",";
    private static readonly byte[] RED_PIXEL = [byte.MaxValue, byte.MinValue, byte.MinValue, byte.MaxValue];
    private static readonly byte[] GREEN_PIXEL = [byte.MinValue, byte.MaxValue, byte.MinValue, byte.MaxValue];

    [TestMethod]
    public void DdsKeepsWholeBlockMipsAndRejectsTruncatedOrUnknownTextures()
    {
        var image = DdsImage.Read(_Dds(DXT5, TWO_BLOCKS, THREE_MIPS, LARGE_BLOCK * BLOCK + LARGE_BLOCK + LARGE_BLOCK));
        Assert.AreEqual(BlockFormat.Bc3, image.Format);
        CollectionAssert.AreEqual(new[] { new DdsLevel(TWO_BLOCKS, TWO_BLOCKS, HEADER, LARGE_BLOCK * BLOCK), new DdsLevel(BLOCK, BLOCK, HEADER + LARGE_BLOCK * BLOCK, LARGE_BLOCK) },
            image.Levels);
        Assert.ThrowsExactly<InvalidDataException>(() => DdsImage.Read(_Dds(DXT1, TWO_BLOCKS, ONE_MIP, SMALL_BLOCK)));
        Assert.ThrowsExactly<InvalidDataException>(() => DdsImage.Read(_Dds(MAGIC, BLOCK, ONE_MIP, SMALL_BLOCK)));
        Assert.ThrowsExactly<InvalidDataException>(() => DdsImage.Read(new byte[HEADER]));
    }

    [TestMethod]
    public void GeometrySharesVertexArraysAndTexturesBetweenParts()
    {
        var geometry = new SceneGeometry();
        var near = _Quad(NEAR_DEPTH, RED);
        var first = geometry.Add([near, near with { Indices = [FIRST, SECOND, THIRD] }, near with { Indices = [] }]);
        var second = geometry.Add([_Quad(FAR_DEPTH, GREEN), _Quad(FAR_DEPTH, RED)]);
        Assert.AreEqual(BLOCK * THIRD + BLOCK, geometry.Vertices.Count);
        CollectionAssert.AreEqual(new[] { RED, GREEN }, geometry.Textures.Select(texture => texture.Name).ToArray());
        var model = geometry.Models[first];
        Assert.HasCount(THIRD, model.Parts);
        Assert.AreEqual(model.Parts[FIRST].VertexOffset, model.Parts[SECOND].VertexOffset);
        Assert.AreEqual(BLOCK, model.VertexCount);
        Assert.AreEqual(-Vector3.UnitX * EDGE / THIRD, model.Center);
        Assert.AreEqual(BLOCK * THIRD, geometry.Models[second].VertexCount);
        Assert.AreEqual(FAR_TEXTURE, geometry.Models[second].Parts[FIRST].Texture);
        Assert.AreEqual(FIRST, geometry.Models[second].Parts[SECOND].Texture);

        var shifted = near with { Uv = Array.ConvertAll(near.Uv, _ => Vector2.One) };
        var third = geometry.Models[geometry.Add([near, shifted])];
        Assert.AreNotEqual(third.Parts[FIRST].VertexOffset, third.Parts[SECOND].VertexOffset);
        Assert.AreEqual(Vector2.One, geometry.Vertices[third.Parts[SECOND].VertexOffset].Uv);
        Assert.AreEqual(Vector2.Zero, geometry.Vertices[third.Parts[FIRST].VertexOffset].Uv);
    }

    [TestMethod]
    public void NormalsFollowTheInverseTransposeOfNonUniformScale()
    {
        const float STRETCH = 2f, CLOSE = 1e-5f;
        var world = Matrix4x4.CreateScale(STRETCH, SECOND, SECOND) * Matrix4x4.CreateTranslation(Vector3.One * CAMERA);
        var normal = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitX + Vector3.UnitY, SceneRenderer.NormalMatrix(world)));
        Assert.IsLessThan(CLOSE, Vector3.Distance(Vector3.Normalize(new Vector3(SECOND / STRETCH, SECOND, NEAR_DEPTH)), normal));
        Assert.AreEqual(Matrix4x4.Identity, SceneRenderer.NormalMatrix(Matrix4x4.CreateTranslation(Vector3.One)));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public unsafe void NearSurfaceWinsInEitherDrawOrderAndFollowsAPosedMesh(bool png)
    {
        var driver = Environment.GetEnvironmentVariable(VULKAN);
        if (string.IsNullOrEmpty(driver))
            Assert.Inconclusive(NO_VULKAN);

        var previous = SDL_GetHint(SDL_HINT_VIDEO_DRIVER);
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, driver, SDL.SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_InitSubSystem(SDL.SDL_InitFlags.SDL_INIT_VIDEO), SDL_GetError());
        try
        {
            using var gpu = new VulkanDevice(null);
            var geometry = new SceneGeometry();
            var near = geometry.Add([_Quad(NEAR_DEPTH, RED, png)]);
            var far = geometry.Add([_Quad(FAR_DEPTH, GREEN, png)]);
            using var renderer = new SceneRenderer(gpu, geometry);
            var eye = -Vector3.UnitY * CAMERA;
            var light = new SceneLight(Vector3.One, -Vector3.UnitZ, Vector3.Zero, Vector3.Zero, FOG, FOG + FOG);
            var view = new SceneView(Matrix4x4.CreateLookAt(eye, Vector3.Zero, Vector3.UnitZ),
                Matrix4x4.CreatePerspectiveFieldOfView(FIELD, SECOND, CLIP_NEAR, CLIP_FAR), eye, light, Vector4.UnitZ);
            SceneInstance[] order = [new(near, Matrix4x4.Identity), new(far, Matrix4x4.Identity)];
            var nearFirst = Capture(order);
            CollectionAssert.AreEqual(nearFirst, Capture(order.Reverse().ToArray()));
            _AssertPixel(nearFirst, FIRST, RED_PIXEL);
            _AssertPixel(nearFirst, (int)SIDE - SECOND, GREEN_PIXEL);

            renderer.Pose(near, geometry.Vertices.Take(BLOCK).Select(vertex => vertex with { Position = vertex.Position + Vector3.UnitX * EDGE }).ToArray());
            var posed = Capture(order);
            _AssertPixel(posed, FIRST, GREEN_PIXEL);
            _AssertPixel(posed, (int)SIDE - SECOND, RED_PIXEL);
            Assert.ThrowsExactly<ArgumentException>(() => renderer.Pose(near, []));

            byte[] Capture(SceneInstance[] instances) => SceneCapture.Rgba(gpu, SIDE, SIDE, (commands, target, width, height) =>
                renderer.Render(commands, target, width, height, view, instances));
        }
        finally
        {
            SDL_QuitSubSystem(SDL.SDL_InitFlags.SDL_INIT_VIDEO);
            if (previous == null)
                SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
            else
                SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, previous, SDL.SDL_HintPriority.SDL_HINT_OVERRIDE);
        }
    }

    private static void _AssertPixel(byte[] rgba, int column, byte[] expected)
    {
        var row = (int)SIDE / THIRD;
        var pixel = rgba.AsSpan((row * (int)SIDE + column) * RGBA, RGBA).ToArray();
        Assert.IsTrue(pixel.Zip(expected).All(pair => Math.Abs(pair.First - pair.Second) <= TOLERANCE), string.Join(SEPARATOR, pixel.Prepend((byte)column)));
    }

    private static CryPart _Quad(float depth, string texture, bool png = false)
    {
        Vector3[] corners = [new(-EDGE, depth, -EDGE), new(NEAR_DEPTH, depth, -EDGE), new(NEAR_DEPTH, depth, EDGE), new(-EDGE, depth, EDGE)];
        if (depth != NEAR_DEPTH)
            corners = Array.ConvertAll(corners, corner => corner with { X = corner.X == NEAR_DEPTH ? EDGE : corner.X });
        var normals = Array.ConvertAll(corners, _ => -Vector3.UnitY);
        var uv = Array.ConvertAll(corners, _ => Vector2.Zero);
        var image = _Image(texture, png);
        return new CryPart(texture, FIRST, corners, normals, uv, [FIRST, SECOND, THIRD, FIRST, THIRD, FOURTH],
            new LyricSurface(NEAR_DEPTH, Vector2.One, Vector2.Zero, null, NEAR_DEPTH, null, Lit: false), image);
    }

    private static LyricDiffuseImage _Image(string texture, bool png)
    {
        if (!png)
            return new(texture, true, _Block(texture == RED ? RED_565 : GREEN_565));

        const int PIXEL_SIDE = 1;
        var rgba = texture == RED ? RED_PIXEL : GREEN_PIXEL;
        return new(texture, false, PngImage.Encode(new(PIXEL_SIDE, PIXEL_SIDE, rgba)));
    }

    private static byte[] _Block(ushort color)
    {
        var bytes = _Dds(DXT1, BLOCK, ONE_MIP, SMALL_BLOCK);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(HEADER), color);
        return bytes;
    }

    private static byte[] _Dds(int fourCc, int side, int mips, int payload)
    {
        var bytes = new byte[HEADER + payload];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, MAGIC);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(SIZE_AT), HEADER_SIZE);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(HEIGHT_AT), side);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(WIDTH_AT), side);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(MIPS_AT), mips);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(FOURCC_AT), fourCc);
        return bytes;
    }
}
