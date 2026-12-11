using System.Numerics;
using System.Runtime.InteropServices;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal static unsafe class PlanarStageView
{
    private const int FIRST = 0;
    private const float HALF = .5f, NO_OFFSET = 0f;
    private const string TITLE = "Planar stage preview", TITLE_SEPARATOR = " · ";
    private static readonly SDL_Color BACKGROUND = new() { r = 19, g = 24, b = 35, a = 255 };
    private static readonly SDL_Color TERRAIN = new() { r = 180, g = 199, b = 219, a = 255 };
    internal static readonly SDL_Color EXIT = new() { r = 70, g = 187, b = 129, a = 255 };
    internal static readonly SDL_Color PICKUP = new() { r = 252, g = 195, b = 63, a = 255 };
    internal static readonly SDL_Color TREASURE = new() { r = 238, g = 138, b = 222, a = 255 };
    internal static readonly SDL_Color PLAYER = new() { r = 85, g = 157, b = 244, a = 255 };
    internal static readonly SDL_Color PROTECTED = new() { r = 185, g = 218, b = 252, a = 255 };
    internal static readonly SDL_Color HAZARD = new() { r = 229, g = 90, b = 103, a = 255 };
    internal static readonly SDL_Color CHECKPOINT = new() { r = 148, g = 114, b = 222, a = 255 };
    internal static readonly SDL_Color LOCKED_PASSAGE = new() { r = 122, g = 133, b = 145, a = 255 };
    internal static readonly SDL_Color PASSAGE = new() { r = 75, g = 201, b = 209, a = 255 };
    internal static readonly SDL_Color SHIELD = new() { r = 96, g = 235, b = 151, a = 255 };
    internal static readonly SDL_Color LAUNCH = new() { r = 242, g = 117, b = 58, a = 255 };
    internal static readonly SDL_Color TARGET = new() { r = 237, g = 140, b = 72, a = 255 };

    public static MenuPlayEnd Play(PlayWindow window, PlanarStageDefinition stage, SaveSlotFiles slot, LocalBundleReader library) =>
        window.Render(TITLE, (_, renderer) =>
        {
            _Check(SDL_SetRenderLogicalPresentation(renderer, PlanarPreviewCamera.WIDTH, PlanarPreviewCamera.HEIGHT, SDL_RendererLogicalPresentation.SDL_LOGICAL_PRESENTATION_LETTERBOX));
            var camera = PlanarPreviewCamera.Create(stage.View, stage.CameraHeight);
            var clip = camera.Clip();
            using var font = new MenuFont(renderer, library);

            var run = stage.Start(slot);
            var hazards = stage.Damage is {} damage ? damage.Hazards.ToArray() : [];
            var checkpoints = stage.Checkpoints.IsDefault ? [] : stage.Checkpoints.ToArray();
            var checkpointIndices = Enumerable.Range(FIRST, checkpoints.Length).ToArray();
            var targets = stage.Homing?.Targets ?? [];
            var targetIndices = Enumerable.Range(FIRST, targets.Length).ToArray();
            var launchPads = stage.LaunchPads.IsDefault ? [] : stage.LaunchPads.ToArray();
            var passages = stage.PassageEntrances();
            var shields = stage.Shields.IsDefault ? [] : stage.Shields.ToArray();
            var shieldIndices = Enumerable.Range(FIRST, shields.Length).ToArray();
            var treasureIndices = Enumerable.Range(FIRST, stage.TreasureCount).ToArray();
            string? shownActor = null;
            return PlanarRunWindow.Play(window, run, current =>
            {
                var feet = current.Motion.Feet;
                var center = feet + new Vector2(NO_OFFSET, stage.Body.Height * HALF);
                var frame = camera.Follow(center);
                ShowActor(window.Handle, TITLE, current.ActorName, ref shownActor);
                _Color(renderer, BACKGROUND);
                _Check(SDL_RenderClear(renderer));
                _SetWorldClip(renderer, clip, stage.CameraHeight.HasValue);
                _DrawBox(renderer, stage.Goal.Exit, EXIT);
                Array.ForEach(hazards, hazard => _DrawBox(renderer, hazard, HAZARD));
                Array.ForEach(launchPads, pad => _DrawBox(renderer, pad.Trigger, LAUNCH));
                Array.ForEach(passages, entrance => _DrawBox(renderer, entrance.Bounds, _PassageColor(entrance, current.ActorName, current.Motion.Depth)));
                Array.ForEach(checkpointIndices.Where(i => checkpoints[i].OnPlane(current.Motion.Depth)).ToArray(), index =>
                    _DrawBox(renderer, checkpoints[index].Trigger, index == current.ActiveCheckpoint ? PROTECTED : CHECKPOINT));
                Array.ForEach(targetIndices, index =>
                    _DrawBox(renderer, targets[index], _TargetColor(index, current.HomingTarget)));
                _Color(renderer, TERRAIN);
                Array.ForEach(ImmutableCollectionsMarshal.AsArray(current.ActiveTerrain)!, edge => _Line(renderer, frame, edge));
                Array.ForEach(Enumerable.Range(FIRST, stage.Pickups.Length).Where(current.PickupVisible).ToArray(),
                    index => _DrawBox(renderer, stage.Pickups[index], PICKUP));
                Array.ForEach(current.LooseRings.ToArray(), ring => _DrawBox(renderer, ring, PICKUP));
                Array.ForEach(shieldIndices.Where(index => !current.CollectedShield(index)).ToArray(),
                    index => _DrawBox(renderer, shields[index], SHIELD));
                Array.ForEach(treasureIndices.Where(index => !current.CollectedTreasure(index)).ToArray(),
                    index => _DrawBox(renderer, stage.Treasures[index].Bounds, TREASURE));
                var min = feet - new Vector2(stage.Body.Radius, NO_OFFSET);
                var max = feet + new Vector2(stage.Body.Radius, stage.Body.Height);
                _DrawBox(renderer, new(min, max), _PlayerColor(current));
                _Check(SDL_SetRenderClipRect(renderer, null));
                PlanarHud.Draw(font, renderer, current, stage.TreasureCount);
                _Check(SDL_RenderPresent(renderer));

                void _DrawBox(SDL_Renderer* target, PlanarTriggerBounds bounds, SDL_Color color) => _Box(target, frame, bounds, color);
            });
        });

    private static void _SetWorldClip(SDL_Renderer* renderer, SDL_Rect clip, bool enabled)
    {
        if (!enabled)
            return;

        _Check(SDL_SetRenderClipRect(renderer, &clip));
    }

    private static SDL_Color _PlayerColor(CrystalAdventureRun run) => run switch
    {
        { Shielded: true } => SHIELD,
        { Protected: true } => PROTECTED,
        _ => PLAYER,
    };

    private static SDL_Color _PassageColor(PlanarPassageEntrance entrance, string? actor, float? depth) => entrance.Allows(actor, depth) ? PASSAGE : LOCKED_PASSAGE;

    private static SDL_Color _TargetColor(int index, int? active) => index == active ? PROTECTED : TARGET;

    internal static void ShowActor(SDL_Window* window, string title, string? actor, ref string? shown)
    {
        if (actor == shown || actor is null)
            return;

        _Check(SDL_SetWindowTitle(window, $"{title}{TITLE_SEPARATOR}{actor}"));
        shown = actor;
    }

    private static void _Line(SDL_Renderer* renderer, PlanarPreviewFrame frame, PlanarTerrainEdge edge)
    {
        if (!frame.TryProject(edge.Start, out var a) || !frame.TryProject(edge.End, out var b))
            return;

        _Check(SDL_RenderLine(renderer, a.X, a.Y, b.X, b.Y));
    }

    private static void _Box(SDL_Renderer* renderer, PlanarPreviewFrame frame, PlanarTriggerBounds bounds, SDL_Color color)
    {
        if (!frame.TryProject(bounds.Min, out var a) || !frame.TryProject(bounds.Max, out var b))
            return;

        var size = new Vector2(b.X - a.X, a.Y - b.Y);
        if (!float.IsFinite(size.X) || !float.IsFinite(size.Y))
            return;

        var rect = new SDL_FRect { x = a.X, y = b.Y, w = size.X, h = size.Y };
        _Color(renderer, color);
        _Check(SDL_RenderRect(renderer, &rect));
    }

    private static void _Color(SDL_Renderer* renderer, SDL_Color color) => _Check(SDL_SetRenderDrawColor(renderer, color.r, color.g, color.b, color.a));

    private static void _Check(bool success)
    {
        if (!success)
            throw new IOException(SDL_GetError());
    }
}
