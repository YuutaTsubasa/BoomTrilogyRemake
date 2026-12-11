using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Display.Hud;
using Boom.Remake.Display.Scene;
using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal static unsafe class PlanarSceneWindow
{
    private const string TITLE = "Planar scene preview";

    public static MenuPlayEnd Play(PlayWindow window, PlanarStageDefinition stage, SaveSlotFiles slot, StaticGlbScene scene, LocalBundleReader library)
    {
        var frame = new PlanarSceneFrame(stage, scene);
        var run = stage.Start(slot);
        if (!SDL_SetWindowTitle(window.Handle, TITLE))
            throw new IOException(SDL_GetError());

        using var gpu = new VulkanDevice(window.Handle);
        using var renderer = new SceneRenderer(gpu, frame.Geometry);
        using var hud = PlanarHud.ReadFont(library) is {} font ? new HudRenderer(gpu, font) : null;
        string? actor = null;
        return PlanarRunWindow.Play(window, run, current =>
        {
            PlanarStageView.ShowActor(window.Handle, TITLE, current.ActorName, ref actor);
            gpu.Present((commands, target, width, height) =>
            {
                frame.Draw(renderer, commands, target, width, height, current);
                hud?.Render(commands, target, width, height,
                    PlanarHud.Quads(hud.Font, current, stage.TreasureCount, checked((int)width), checked((int)height)));
            });
        });
    }
}

internal sealed unsafe class PlanarSceneFrame
{
    private const float HALF = .5f;
    private const int UNBOUND = -1;
    private readonly PlanarSceneDepth _depth;
    private readonly PlanarPreviewCamera _camera;
    private readonly PlanarSceneMarkers _markers;
    private readonly SceneInstance[] _instances;
    private readonly int[] _pickupIndices;
    private readonly float _actorHeight;
    public SceneGeometry Geometry { get; }

    public PlanarSceneFrame(PlanarStageDefinition stage, StaticGlbScene scene)
    {
        (Geometry, _instances) = StaticSceneVisuals.Build(scene);
        _depth = PlanarSceneDepth.From(StaticSceneVisuals.WorldPoints(scene));
        _camera = PlanarPreviewCamera.Create(stage.View, stage.CameraHeight);
        var nodes = stage.PickupNodes.IsDefault ? [] : stage.PickupNodes.Select((name, i) => (name, i)).ToDictionary(pair => pair.name, pair => pair.i, StringComparer.Ordinal);
        _pickupIndices = Array.ConvertAll(scene.Placements, p => p.Name is {} name ? nodes.GetValueOrDefault(name, UNBOUND) : UNBOUND);
        var placements = scene.Placements.Select(p => p.Name).OfType<string>().ToHashSet(StringComparer.Ordinal);
        _markers = new(Geometry, stage, _pickupIndices.ToHashSet(), placements);
        _actorHeight = stage.Body.Height;
    }

    public void Draw(SceneRenderer renderer, SDL_GPUCommandBuffer* commands, SDL_GPUTexture* target, uint width, uint height,
        CrystalAdventureRun run)
    {
        var w = checked((int)width);
        var h = checked((int)height);
        var frame = _camera.Follow(run.Motion.Feet + Vector2.UnitY * (_actorHeight * HALF));
        var view = PlanarCaptureView.Create(frame, _depth, w, h);
        var visible = Scenery(run).Concat(_markers.Frame(run, _depth.Max, view.Eye.Z)).ToArray();
        renderer.Render(commands, target, width, height, view, visible, sortTransparent: true, _camera.Clip(w, h));
    }

    internal IEnumerable<SceneInstance> Scenery(CrystalAdventureRun run) => _instances.Where((_, i) =>
        _pickupIndices[i] == UNBOUND || !run.CollectedPickup(_pickupIndices[i]));
}
