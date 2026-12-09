using System.Buffers.Binary;
using System.Diagnostics;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Checks;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Images;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed partial class StaticSceneCaptureChecks
{
    private readonly record struct PreviewFace(byte Blend, byte Cull, byte Alpha, float Opacity,
        bool Reverse = false, bool Mirror = false, bool SingleSided = false, float Scale = FULL_FACTOR,
        Vector3? Tint = null, Vector4? VertexColor = null, bool WithoutTexture = false);

    private const string VIDEO = "BOOM_VULKAN_TEST_VIDEO", SDL_VIDEO = "SDL_VIDEO_DRIVER", SDL_AUDIO = "SDL_AUDIO_DRIVER";
    private const string ID = "sc.scene.fixture", BUNDLE = "fixture.boomassets", PNG = "capture.png";
    private const string LINKS = "links", LINK_SUFFIX = ".asset.json", SCENE_SUFFIX = ".glb";
    private const string DOTNET = "dotnet", PACKER = "Boom.AssetLinks.dll", PLAYER = "Boom.Player.dll";
    private const string PACK = "pack-local", CAPTURE = "capture-static-scene", SILENT = "dummy", NEAR_NAME = "near", FAR_NAME = "far";
    private const string NO_DRIVER = "Set BOOM_VULKAN_TEST_VIDEO when a Vulkan driver is available for SDL GPU.";
    private const string FOREGROUND = "The correct layer should show at the center.", BACKGROUND = "The exposed part of the background should be green.";
    private const byte BLEND_MODE = 0, CULL_MODE = 0, MASK_CULL_MODE = 1, ALPHA_BLEND = 2, ADDITIVE_BLEND = 3;
    private const byte ON = byte.MaxValue, OFF = byte.MinValue, HALF_ALPHA = 128;
    private const float FULL_FACTOR = 1f, HALF_FACTOR = .5f, ZERO_FACTOR = 0f, TINY_SCALE = 1e-16f;
    private const bool HIDDEN = false, LIT = false;
    private const uint NEAR = 1, FAR = 2, NO_TEXTURE = 0;
    private const int FIRST = 0, SECOND = 1, THIRD = 2, HALF = 2, PIXEL = 1, RGBA = 4, SUCCESS = 0, FAILURE = 1;
    private const int RED = 0, GREEN = 1, BLUE = 2, ALPHA = 3;
    private const float EDGE = .24f, SHIFT = .08f, FRONT = .4f, BASE = 0f;
    private const string RECIPE =
        """{"version":1,"id":"sc.scene.fixture","game":"sc","kind":"scene","source":"/Levels/Fixture/All_Combined.asan.cooked","format":"glb","parameters":{}}""";
    private const int FOURTH_CORNER = 3;
    private const float SHORT_EDGE = .05f, LONG_EDGE = 5f, OUTLIER = 1000f, MIN_FRAME = .8f, MAX_FRAME = .95f;
    private const float DISTANT_Z = 1e9f, CLIPPED_Z = 1e8f, CLIPPED_WIDTH = 11f;
    private const string UNFRAMEABLE = "Static scene camera cannot frame the geometry.";
    private const int TOLERANCE = 1, QUARTER_CHANNEL = 64, HALF_CHANNEL = 128, THREE_QUARTERS = 191;
    private const int HALF_LINEAR_CHANNEL = 188, MODULATED_SRGB_CHANNEL = 66;
    private const int GLB_JSON_LENGTH = 12, GLB_JSON = 20, GLB_CHUNK_HEADER = 8;
    private const bool YES = true, NO = false;
    private const string MATERIALS = "materials", DOUBLE_SIDED = "doubleSided";
    private static readonly PreviewFace BACK = new(BLEND_MODE, CULL_MODE, ON, FULL_FACTOR);
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    [DataRow(CULL_MODE, ON, FULL_FACTOR, RED, GREEN)]
    [DataRow(CULL_MODE, OFF, FULL_FACTOR, RED, GREEN)]
    [DataRow(MASK_CULL_MODE, ON, FULL_FACTOR, RED, GREEN)]
    [DataRow(MASK_CULL_MODE, ON, HALF_FACTOR, RED, GREEN)]
    [DataRow(MASK_CULL_MODE, OFF, FULL_FACTOR, GREEN, RED)]
    [DataRow(MASK_CULL_MODE, HALF_ALPHA, HALF_FACTOR, GREEN, RED)]
    [DataRow(MASK_CULL_MODE, ON, ZERO_FACTOR, GREEN, RED)]
    public void CaptureUsesEmbeddedPngsAndAppliesMaskBeforeDepth(byte cull, byte alpha, float factor, int winner, int hidden)
    {
        var row = _CenterRow(_Capture(new(BLEND_MODE, cull, alpha, factor), BACK));
        Assert.IsTrue(_IsColor(row.Span, row.Length / RGBA / HALF, winner, hidden), FOREGROUND);
        Assert.IsTrue(Enumerable.Range(FIRST, row.Length / RGBA).Any(column => _IsColor(row.Span, column, GREEN, RED)), BACKGROUND);
    }

    [TestMethod]
    [DataRow(ALPHA_BLEND, HALF_CHANNEL)]
    [DataRow(ADDITIVE_BLEND, byte.MaxValue)]
    public void BlendsForegroundWithoutWritingOpaqueColor(byte blend, int green)
    {
        var row = _CenterRow(_Capture(new(blend, CULL_MODE, ON, HALF_FACTOR), BACK));
        _CheckCenter(row, HALF_CHANNEL, green);
    }

    [TestMethod]
    [DataRow(ALPHA_BLEND)]
    [DataRow(ADDITIVE_BLEND)]
    public void OpaqueForegroundOccludesBothBlendModes(byte blend)
    {
        var row = _CenterRow(_Capture(BACK, BACK with { Blend = blend, Opacity = HALF_FACTOR }));
        Assert.IsTrue(_IsColor(row.Span, row.Length / RGBA / HALF, RED, GREEN), FOREGROUND);
    }

    [TestMethod]
    [DataRow(NO)]
    [DataRow(YES)]
    public void SortsTransparentLayersBackToFront(bool sameMesh)
    {
        var front = new PreviewFace(ALPHA_BLEND, CULL_MODE, ON, HALF_FACTOR);
        var nearFirst = _Capture(front, front, sameMesh: sameMesh);
        var farFirst = _Capture(front, front, reversePlacements: YES, sameMesh: sameMesh);
        _CheckCenter(_CenterRow(nearFirst), HALF_CHANNEL, QUARTER_CHANNEL);
        CollectionAssert.AreEqual(nearFirst.Rgba, farFirst.Rgba);
    }

    [TestMethod]
    [DataRow(NO, NO, NO, RED, GREEN)]
    [DataRow(NO, NO, YES, RED, GREEN)]
    [DataRow(YES, NO, YES, GREEN, RED)]
    [DataRow(YES, NO, NO, RED, GREEN)]
    [DataRow(NO, YES, YES, RED, GREEN)]
    public void CullsOnlyBackFacingSingleSidedGeometry(bool reverse, bool mirror, bool singleSided, int winner, int hidden)
    {
        var row = _CenterRow(_Capture(BACK with { Reverse = reverse, Mirror = mirror, SingleSided = singleSided }, BACK));
        Assert.IsTrue(_IsColor(row.Span, row.Length / RGBA / HALF, winner, hidden), FOREGROUND);
    }

    [TestMethod]
    public void PreservesWindingWhenTheFloatDeterminantWouldUnderflow()
    {
        var row = _CenterRow(_Capture(BACK with { Mirror = YES, SingleSided = YES, Scale = TINY_SCALE }, BACK));
        Assert.IsTrue(_IsColor(row.Span, row.Length / RGBA / HALF, RED, GREEN), FOREGROUND);
    }

    [TestMethod]
    [DataRow(HALF_FACTOR, FULL_FACTOR, NO, HALF_CHANNEL)]
    [DataRow(FULL_FACTOR, HALF_FACTOR, NO, HALF_CHANNEL)]
    [DataRow(HALF_FACTOR, HALF_FACTOR, NO, QUARTER_CHANNEL)]
    [DataRow(HALF_FACTOR, HALF_FACTOR, YES, QUARTER_CHANNEL)]
    public void MultipliesMaterialAndVertexColors(float tint, float vertex, bool withoutTexture, int expected)
    {
        var face = BACK with { Tint = Vector3.UnitX * tint, VertexColor = new(new Vector3(vertex), FULL_FACTOR), WithoutTexture = withoutTexture };
        _CheckCenter(_CenterRow(_Capture(face, BACK)), expected, OFF);
    }

    [TestMethod]
    public void UsesVertexAlphaForMask()
    {
        var face = BACK with { Opacity = HALF_FACTOR, VertexColor = new(Vector3.One, HALF_FACTOR) };
        var masked = _CenterRow(_Capture(face with { Cull = MASK_CULL_MODE }, BACK));
        Assert.IsTrue(_IsColor(masked.Span, masked.Length / RGBA / HALF, GREEN, RED), FOREGROUND);
    }

    [TestMethod]
    [DataRow(FULL_FACTOR, ON, FULL_FACTOR, HALF_LINEAR_CHANNEL)]
    [DataRow(float.Epsilon, ON, FULL_FACTOR, HALF_LINEAR_CHANNEL)]
    [DataRow(FULL_FACTOR, HALF_ALPHA, HALF_FACTOR, MODULATED_SRGB_CHANNEL)]
    public void AppliesBothDirectionalLightsOnlyToTheMatchingPlacement(float directionScale, byte albedo, float tint, int expected)
    {
        var row = _CenterRow(_Capture(path => _WriteLightingScene(path, directionScale, albedo, tint)));
        var columns = Enumerable.Range(FIRST, row.Length / RGBA).ToArray();
        Assert.IsTrue(columns.Any(column => _HasRgb(row.Span, column, expected, expected, OFF)));
        Assert.IsTrue(columns.Any(column => _HasRgb(row.Span, column, OFF, OFF, expected)));
    }

    private static bool _HasRgb(ReadOnlySpan<byte> row, int column, int red, int green, int blue)
    {
        var pixel = row.Slice(column * RGBA, RGBA);
        return Math.Abs(pixel[RED] - red) <= TOLERANCE && Math.Abs(pixel[GREEN] - green) <= TOLERANCE
            && Math.Abs(pixel[BLUE] - blue) <= TOLERANCE;
    }

    [TestMethod]
    public void MultipliesVertexAndMaterialAlphaBeforeBlending()
    {
        var face = BACK with { Blend = ALPHA_BLEND, Opacity = HALF_FACTOR, VertexColor = new(Vector3.One, HALF_FACTOR) };
        _CheckCenter(_CenterRow(_Capture(face, BACK)), QUARTER_CHANNEL, THREE_QUARTERS);
    }

    [TestMethod]
    [DataRow(YES)]
    [DataRow(NO)]
    public void FitsTheLimitingViewportAxisAndIgnoresUnindexedVertices(bool wide)
    {
        var image = _Capture(path => _WriteFramingScene(path, wide ? LONG_EDGE : SHORT_EDGE, wide ? SHORT_EDGE : LONG_EDGE));
        var axis = wide ? image.Width : image.Height;
        var actual = Enumerable.Range(FIRST, axis).Count(index =>
        {
            var x = wide ? index : image.Width / HALF;
            var y = wide ? image.Height / HALF : index;
            return image.Rgba[(y * image.Width + x) * RGBA + RED] == ON;
        });
        Assert.IsTrue(actual >= axis * MIN_FRAME && actual <= axis * MAX_FRAME);
    }

    [TestMethod]
    [DataRow(DISTANT_Z, LONG_EDGE, SHORT_EDGE)]
    [DataRow(CLIPPED_Z, CLIPPED_WIDTH, FULL_FACTOR)]
    public void ReportsWhenPlacementPrecisionMakesTheViewInvalid(float z, float x, float y)
    {
        var result = _CaptureResult(path => _WriteFramingScene(path, x, y, z), out var output);
        result.ExpectExit(FAILURE);
        Assert.Contains(UNFRAMEABLE, result.Error);
        Assert.IsFalse(File.Exists(output));
    }

    private RgbaImage _Capture(PreviewFace front, PreviewFace back, bool reversePlacements = false, bool sameMesh = false) =>
        _Capture(path => _WriteScene(path, front, back, reversePlacements, sameMesh));

    private RgbaImage _Capture(Action<string> write)
    {
        _CaptureResult(write, out var output).ExpectExit(SUCCESS);
        return PngImage.Decode(File.ReadAllBytes(output));
    }

    private CheckProcess _CaptureResult(Action<string> write, out string output, params string[] suffix)
    {
        return _RunCapture(out output, () => _PackScene(write), null, suffix);
    }

    private CheckProcess _RunCapture(out string output, Func<string> pack, string? stageId, params string[] suffix)
    {
        var driver = Environment.GetEnvironmentVariable(VIDEO);
        if (string.IsNullOrEmpty(driver))
            Assert.Inconclusive(NO_DRIVER);

        var path = _directory.FullName;
        var start = new ProcessStartInfo(DOTNET) { WorkingDirectory = path };
        start.Environment[SDL_VIDEO] = driver;
        start.Environment[SDL_AUDIO] = SILENT;
        output = Path.Combine(path, PNG);
        var args = stageId is null ? new[] { ID, output }.Concat(suffix) : [output, StaticSceneCapture.BUNDLED_PLANAR, stageId];
        return CheckProcess.Run(start, [Path.Combine(AppContext.BaseDirectory, PLAYER), CAPTURE, pack(), .. args]);
    }

    private string _PackScene(Action<string> write, string? stage = null)
    {
        var path = _directory.FullName;
        var links = _directory.CreateSubdirectory(LINKS).FullName;
        File.WriteAllText(Path.Combine(links, ID + LINK_SUFFIX), RECIPE);
        write(Path.Combine(path, ID + SCENE_SUFFIX));
        var bundle = Path.Combine(path, BUNDLE);
        var manifest = stage is null ? Array.Empty<string>() : [_Manifest(stage)];
        CheckProcess.Dotnet(path, [Path.Combine(AppContext.BaseDirectory, PACKER), PACK, links, path, bundle, .. manifest]).ExpectExit(SUCCESS);
        return bundle;
    }

    private const string BUNDLED_STAGE_ID = "preview.stage";

    private string _Manifest(string stage)
    {
        const string ORIGINAL = "original/preview", STAGE_FILE = "stage.json", MANIFEST = "share.json";
        const int VERSION = 1;
        var original = _directory.CreateSubdirectory(ORIGINAL).FullName;
        var stagePath = Path.Combine(original, STAGE_FILE);
        File.WriteAllText(stagePath, stage);
        var items = new Dictionary<string, string> { [BUNDLED_STAGE_ID] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(stagePath))) };
        var manifest = Path.Combine(_directory.FullName, MANIFEST);
        File.WriteAllText(manifest, JsonSerializer.Serialize(new { version = VERSION, items }));
        return manifest;
    }

    private static ReadOnlyMemory<byte> _CenterRow(RgbaImage image) =>
        image.Rgba.AsMemory(image.Height / HALF * image.Width * RGBA, image.Width * RGBA);

    private static void _CheckCenter(ReadOnlyMemory<byte> row, int red, int green)
    {
        var center = row.Span.Slice(row.Length / RGBA / HALF * RGBA, RGBA);
        Assert.AreEqual((double)red, center[RED], TOLERANCE);
        Assert.AreEqual((double)green, center[GREEN], TOLERANCE);
        Assert.AreEqual(OFF, center[BLUE]);
    }

    private static bool _IsColor(ReadOnlySpan<byte> row, int column, int bright, int dark)
    {
        var pixel = row.Slice(column * RGBA, RGBA);
        return pixel[bright] == byte.MaxValue && pixel[dark] == byte.MinValue && pixel[BLUE] == byte.MinValue && pixel[ALPHA] == byte.MaxValue;
    }

    private static void _WriteFramingScene(string path, float x, float y, float z = BASE)
    {
        HandheldVertex[] vertices =
        [
            new(new(-x, -y, BASE), Vector3.UnitZ, Vector2.Zero, Vector4.One),
            new(new(x, -y, BASE), Vector3.UnitZ, Vector2.Zero, Vector4.One),
            new(new(x, y, BASE), Vector3.UnitZ, Vector2.Zero, Vector4.One),
            new(new(-x, y, BASE), Vector3.UnitZ, Vector2.Zero, Vector4.One),
            new(new(OUTLIER), Vector3.UnitZ, Vector2.Zero, Vector4.One)
        ];
        var meshes = new Dictionary<uint, HandheldMesh>
        {
            [NEAR] = new(NEAR, [new(NEAR, vertices, [FIRST, SECOND, THIRD, FIRST, THIRD, FOURTH_CORNER])])
        };
        using var file = File.Create(path);
        StaticSceneGlb.Write(file, ID, meshes, [new(NEAR_NAME, NEAR, Matrix4x4.CreateTranslation(BASE, BASE, z))]);
    }

    private static void _WriteLightingScene(string path, float directionScale, byte albedo, float tint)
    {
        HandheldVertex[] vertices =
        [
            new(new(-EDGE, -EDGE, BASE), Vector3.UnitZ, Vector2.Zero, Vector4.One),
            new(new(EDGE, -EDGE, BASE), Vector3.UnitZ, Vector2.Zero, Vector4.One),
            new(new(BASE, EDGE, BASE), Vector3.UnitZ, Vector2.Zero, Vector4.One)
        ];
        var meshes = new Dictionary<uint, HandheldMesh> { [NEAR] = new(NEAR, [new(NEAR, vertices, [FIRST, SECOND, THIRD])]) };
        var materials = new Dictionary<uint, HandheldMaterialHeader>
        {
            [NEAR] = new(NEAR, NEAR, new(Vector3.One * tint, FULL_FACTOR), Hidden: HIDDEN, Lit: YES, BLEND_MODE, CULL_MODE)
        };
        var textures = new Dictionary<uint, RgbaImage> { [NEAR] = new(PIXEL, PIXEL, [albedo, albedo, albedo, ON]) };
        StaticSceneNode[] nodes = [new(NEAR_NAME, NEAR, Matrix4x4.CreateTranslation(-EDGE * HALF, BASE, BASE), NEAR),
            new(FAR_NAME, NEAR, Matrix4x4.CreateTranslation(EDGE * HALF, BASE, BASE), FAR)];
        StaticSceneLight[] lights = [new(NEAR, Vector3.UnitX * HALF_FACTOR, Vector3.UnitZ * directionScale),
            new(NEAR, Vector3.UnitY * HALF_FACTOR, Vector3.UnitZ), new(FAR, Vector3.UnitZ * HALF_FACTOR, Vector3.Zero)];
        using var file = File.Create(path);
        StaticSceneGlb.Write(file, ID, meshes, nodes, materials, textures, lights);
    }

    private static void _WriteScene(string path, PreviewFace front, PreviewFace back, bool reversePlacements, bool sameMesh)
    {
        HandheldVertex[] vertices =
        [
            new(new(-EDGE, -EDGE, BASE), Vector3.UnitZ, Vector2.Zero, Vector4.One),
            new(new(EDGE, -EDGE, BASE), Vector3.UnitZ, Vector2.UnitX, Vector4.One),
            new(new(BASE, EDGE, BASE), Vector3.UnitZ, Vector2.UnitY, Vector4.One)
        ];
        ushort[] indices = [FIRST, SECOND, THIRD];
        var meshes = new Dictionary<uint, HandheldMesh>
        {
            [NEAR] = new(NEAR, [new(NEAR, Array.ConvertAll(vertices, vertex => vertex with { Position = vertex.Position / front.Scale, Color = front.VertexColor ?? vertex.Color }),
                front.Reverse ? [FIRST, THIRD, SECOND] : indices)]),
            [FAR] = new(FAR, [new(FAR, vertices, indices)])
        };
        var materials = new Dictionary<uint, HandheldMaterialHeader>
        {
            [NEAR] = new(NEAR, front.WithoutTexture ? NO_TEXTURE : NEAR, new(front.Tint ?? Vector3.One, front.Opacity), Hidden: HIDDEN, Lit: LIT, front.Blend, front.Cull),
            [FAR] = new(FAR, FAR, new(Vector3.One, back.Opacity), Hidden: HIDDEN, Lit: LIT, back.Blend, back.Cull)
        };
        var textures = new Dictionary<uint, RgbaImage>
        {
            [NEAR] = new(PIXEL, PIXEL, [ON, OFF, OFF, front.Alpha]),
            [FAR] = new(PIXEL, PIXEL, [OFF, ON, OFF, back.Alpha])
        };
        var nearShift = new Vector3(-SHIFT, BASE, FRONT);
        var farShift = Vector3.UnitX * SHIFT;
        using var result = new MemoryStream();
        if (sameMesh)
            _WriteSharedMesh(result, meshes, materials, textures, nearShift, farShift, reversePlacements);
        else
        {
            var x = front.Mirror ? -front.Scale : front.Scale;
            var placement = Matrix4x4.CreateScale(x, front.Scale, front.Scale) * Matrix4x4.CreateTranslation(nearShift);
            StaticSceneNode[] nodes = [new(NEAR_NAME, NEAR, placement), new(FAR_NAME, FAR, Matrix4x4.CreateTranslation(farShift))];
            if (reversePlacements)
                Array.Reverse(nodes);

            StaticSceneGlb.Write(result, ID, meshes, nodes, materials, textures);
        }

        using var file = File.Create(path);
        if (!front.SingleSided)
        {
            result.WriteTo(file);
            return;
        }

        _SingleSided(file, result.ToArray());
    }

    private static void _WriteSharedMesh(Stream output, Dictionary<uint, HandheldMesh> meshes,
        Dictionary<uint, HandheldMaterialHeader> materials, Dictionary<uint, RgbaImage> textures,
        Vector3 near, Vector3 far, bool reversed)
    {
        var first = _Shift(meshes[NEAR].Parts.Single(), near);
        var second = _Shift(meshes[FAR].Parts.Single(), far);
        meshes[NEAR] = new(NEAR, reversed ? [second, first] : [first, second]);
        StaticSceneGlb.Write(output, ID, meshes, [new(NEAR_NAME, NEAR, Matrix4x4.Identity)], materials, textures);
    }

    private static HandheldMeshPart _Shift(HandheldMeshPart part, Vector3 offset) =>
        part with { Vertices = Array.ConvertAll(part.Vertices, vertex => vertex with { Position = vertex.Position + offset }) };

    private static void _SingleSided(Stream output, byte[] original)
    {
        var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(original.AsSpan(GLB_JSON_LENGTH));
        var document = JsonNode.Parse(original.AsSpan(GLB_JSON, jsonLength))!;
        document[MATERIALS]![FIRST]![DOUBLE_SIDED] = NO;
        using var json = new MemoryStream();
        JsonSerializer.Serialize(json, document);
        using var binary = new MemoryStream();
        binary.Write(original.AsSpan(GLB_JSON + jsonLength + GLB_CHUNK_HEADER));
        GlbContainer.Write(output, json, binary);
    }
}
