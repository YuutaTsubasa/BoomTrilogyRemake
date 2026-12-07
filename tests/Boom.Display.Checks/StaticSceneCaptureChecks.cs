using System.Diagnostics;
using System.Numerics;
using Boom.Checks;
using Boom.Remake.Assets;
using Boom.Remake.Images;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class StaticSceneCaptureChecks
{
    private const string VIDEO = "BOOM_VULKAN_TEST_VIDEO", SDL_VIDEO = "SDL_VIDEO_DRIVER", SDL_AUDIO = "SDL_AUDIO_DRIVER";
    private const string ID = "sc.scene.fixture", BUNDLE = "fixture.boomassets", PNG = "capture.png";
    private const string LINKS = "links", LINK_SUFFIX = ".asset.json", SCENE_SUFFIX = ".glb";
    private const string DOTNET = "dotnet", PACKER = "Boom.AssetLinks.dll", PLAYER = "Boom.Player.dll";
    private const string PACK = "pack-local", CAPTURE = "capture-static-scene", SILENT = "dummy", NEAR_NAME = "near", FAR_NAME = "far";
    private const string NO_DRIVER = "Set BOOM_VULKAN_TEST_VIDEO when a Vulkan driver is available for SDL GPU.";
    private const string FOREGROUND = "The correct layer should show at the center.", BACKGROUND = "The exposed part of the background should be green.";
    private const byte BLEND_MODE = 0, CULL_MODE = 0, MASK_CULL_MODE = 1;
    private const byte ON = byte.MaxValue, OFF = byte.MinValue, HALF_ALPHA = 128;
    private const float FULL_FACTOR = 1f, HALF_FACTOR = .5f, ZERO_FACTOR = 0f;
    private const bool HIDDEN = false, LIT = false;
    private const uint NEAR = 1, FAR = 2;
    private const int FIRST = 0, SECOND = 1, THIRD = 2, HALF = 2, PIXEL = 1, RGBA = 4, SUCCESS = 0;
    private const int RED = 0, GREEN = 1, BLUE = 2, ALPHA = 3;
    private const float EDGE = .24f, SHIFT = .08f, FRONT = .4f, BASE = 0f;
    private const string RECIPE =
        """{"version":1,"id":"sc.scene.fixture","game":"sc","kind":"scene","source":"/Levels/Fixture/All_Combined.asan.cooked","format":"glb","parameters":{}}""";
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
        var driver = Environment.GetEnvironmentVariable(VIDEO);
        if (string.IsNullOrEmpty(driver))
            Assert.Inconclusive(NO_DRIVER);

        var path = _directory.FullName;
        var links = _directory.CreateSubdirectory(LINKS).FullName;
        File.WriteAllText(Path.Combine(links, ID + LINK_SUFFIX), RECIPE);
        _WriteScene(Path.Combine(path, ID + SCENE_SUFFIX), cull, alpha, factor);
        var bundle = Path.Combine(path, BUNDLE);
        CheckProcess.Dotnet(path, Path.Combine(AppContext.BaseDirectory, PACKER), PACK, links, path, bundle).ExpectExit(SUCCESS);
        var start = new ProcessStartInfo(DOTNET) { WorkingDirectory = path };
        start.Environment[SDL_VIDEO] = driver;
        start.Environment[SDL_AUDIO] = SILENT;
        var output = Path.Combine(path, PNG);
        CheckProcess.Run(start, Path.Combine(AppContext.BaseDirectory, PLAYER), CAPTURE, bundle, ID, output)
            .ExpectExit(SUCCESS);

        var image = PngImage.Decode(File.ReadAllBytes(output));
        var row = image.Rgba.AsMemory(image.Height / HALF * image.Width * RGBA, image.Width * RGBA);
        Assert.IsTrue(_IsColor(row.Span, image.Width / HALF, winner, hidden), FOREGROUND);
        Assert.IsTrue(Enumerable.Range(FIRST, image.Width).Any(column => _IsColor(row.Span, column, GREEN, RED)),
            BACKGROUND);
    }

    private static bool _IsColor(ReadOnlySpan<byte> row, int column, int bright, int dark)
    {
        var pixel = row.Slice(column * RGBA, RGBA);
        return pixel[bright] == byte.MaxValue && pixel[dark] == byte.MinValue && pixel[BLUE] == byte.MinValue && pixel[ALPHA] == byte.MaxValue;
    }

    private static void _WriteScene(string path, byte cull, byte alpha, float factor)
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
            [NEAR] = new(NEAR, [new(NEAR, vertices, indices)]),
            [FAR] = new(FAR, [new(FAR, vertices, indices)])
        };
        var materials = new Dictionary<uint, HandheldMaterialHeader>
        {
            [NEAR] = new(NEAR, NEAR, new(Vector3.One, factor), Hidden: HIDDEN, Lit: LIT, BLEND_MODE, cull),
            [FAR] = new(FAR, FAR, Vector4.One, Hidden: HIDDEN, Lit: LIT, BLEND_MODE, CULL_MODE)
        };
        var textures = new Dictionary<uint, RgbaImage>
        {
            [NEAR] = new(PIXEL, PIXEL, [ON, OFF, OFF, alpha]),
            [FAR] = new(PIXEL, PIXEL, [OFF, ON, OFF, ON])
        };
        using var file = File.Create(path);
        StaticSceneGlb.Write(file, ID, meshes,
            [new(NEAR_NAME, NEAR, Matrix4x4.CreateTranslation(-SHIFT, BASE, FRONT)), new(FAR_NAME, FAR, Matrix4x4.CreateTranslation(SHIFT, BASE, BASE))],
            materials, textures);
    }
}
