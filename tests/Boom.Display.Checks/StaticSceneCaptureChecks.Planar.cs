using Boom.Checks;
using Boom.Remake.Images;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

public sealed partial class StaticSceneCaptureChecks
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PlanarCaptureAlignsTheWorldAndClipsTheSideMargins(bool bundled)
    {
        const string STAGE = "authored-stage.json", PLANAR = "--planar-stage";
        const string JSON = """
            {
              "version": 1, "spawn": {"x": 0, "y": 1.5},
              "view": {"min": {"x": -2, "y": -8}, "max": {"x": 2, "y": 8}}, "cameraHeight": 8,
              "body": {"radius": 0.25, "height": 1, "groundSnap": 0.1, "walkableNormal": 0.5},
              "tuning": {"speed": 6, "acceleration": 60, "gravity": 60, "terminalSpeed": 8, "jumpSpeed": 12},
              "goal": {"stageId": "fixture", "exit": {"min": {"x": 0, "y": 0}, "max": {"x": 1, "y": 1}}, "targetRings": 0, "targetTicks": 1},
              "terrain": [], "pickups": []
            }
            """;
        const int FIRST_VISIBLE_PIXEL = 460, ONE_PIXEL = 1;
        var stage = Path.Combine(_directory.FullName, STAGE);
        File.WriteAllText(stage, JSON);
        const string SCENE_PROPERTY = "\"sceneAsset\":\"sc.scene.fixture\", \"version\":";
        const string VERSION_PROPERTY = "\"version\":";
        string output;
        if (bundled)
        {
            var json = JSON.Replace(VERSION_PROPERTY, SCENE_PROPERTY, StringComparison.Ordinal);
            _RunCapture(out output, () => _PackScene(path => _WriteFramingScene(path, LONG_EDGE, LONG_EDGE), json), BUNDLED_STAGE_ID).ExpectExit(SUCCESS);
        }
        else
        {
            _CaptureResult(path => _WriteFramingScene(path, LONG_EDGE, LONG_EDGE), out output, PLANAR, stage).ExpectExit(SUCCESS);
        }

        var image = PngImage.Decode(File.ReadAllBytes(output));
        var row = _CenterRow(image).Span;

        Assert.IsTrue(_HasRgb(row, image.Width / HALF, ON, ON, ON));
        Assert.IsTrue(_HasRgb(row, FIRST_VISIBLE_PIXEL + ONE_PIXEL, ON, ON, ON));
        Assert.IsTrue(_HasRgb(row, FIRST_VISIBLE_PIXEL - ONE_PIXEL, OFF, OFF, OFF));
        var stride = image.Width * RGBA;
        Assert.IsTrue(_HasRgb(image.Rgba.AsSpan(FIRST, stride), image.Width / HALF, OFF, OFF, OFF));
        Assert.IsTrue(_HasRgb(image.Rgba.AsSpan((image.Height - ONE_PIXEL) * stride, stride), image.Width / HALF, ON, ON, ON));
    }

    [TestMethod]
    [DataRow(StaticSceneCapture.PLANAR)]
    [DataRow(StaticSceneCapture.BUNDLED_PLANAR)]
    public void CaptureOptionWithoutStageCannotBeUsedAsTheOutput(string option)
    {
        var root = _directory.FullName;
        var bundle = _PackScene(path => _WriteFramingScene(path, LONG_EDGE, LONG_EDGE));
        var result = CheckProcess.Dotnet(root, Path.Combine(AppContext.BaseDirectory, PLAYER), CAPTURE, bundle, ID, option);

        result.ExpectExit(FAILURE);
        Assert.Contains(StaticSceneCapture.USAGE, result.Error);
        Assert.IsFalse(File.Exists(Path.Combine(root, option)));
    }

    [TestMethod]
    public void PlanarCaptureDoesNotFogVisibleOffCenterLighting()
    {
        const string STAGE = "lit-stage.json", PLANAR = "--planar-stage";
        const string JSON = """
            {
              "version": 1, "spawn": {"x": -5, "y": -0.5},
              "view": {"min": {"x": -16, "y": -8}, "max": {"x": 16, "y": 8}}, "cameraHeight": 9,
              "body": {"radius": 0.25, "height": 1, "groundSnap": 0.1, "walkableNormal": 0.5},
              "tuning": {"speed": 6, "acceleration": 60, "gravity": 60, "terminalSpeed": 8, "jumpSpeed": 12},
              "goal": {"stageId": "fixture", "exit": {"min": {"x": 0, "y": 0}, "max": {"x": 1, "y": 1}}, "targetRings": 0, "targetTicks": 1},
              "terrain": [], "pickups": []
            }
            """;
        var stage = Path.Combine(_directory.FullName, STAGE);
        File.WriteAllText(stage, JSON);
        _CaptureResult(path => _WriteLightingScene(path, FULL_FACTOR, ON, FULL_FACTOR), out var output, PLANAR, stage).ExpectExit(SUCCESS);
        var image = PngImage.Decode(File.ReadAllBytes(output));
        var row = _CenterRow(image);

        Assert.IsTrue(Enumerable.Range(FIRST, image.Width)
            .Any(column => _HasRgb(row.Span, column, HALF_LINEAR_CHANNEL, HALF_LINEAR_CHANNEL, OFF)));
    }
}
