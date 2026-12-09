using System.Numerics;
using Boom.Remake.Engine;
using SDL;

namespace Boom.Remake.Player;

internal readonly record struct PlanarPreviewFrame(Vector2 Min, Vector2 Size, float Scale, Vector2 Margin)
{
    public Vector2 Project(Vector2 world) => Margin + new Vector2(world.X - Min.X, Size.Y - (world.Y - Min.Y)) * Scale;

    public bool TryProject(Vector2 world, out Vector2 screen)
    {
        screen = Project(world);
        return float.IsFinite(screen.X) && float.IsFinite(screen.Y);
    }
}

internal readonly record struct PlanarPreviewCamera(PlanarTriggerBounds Bounds, Vector2 Size, float Scale, Vector2 Margin)
{
    public const int WIDTH = 1280, HEIGHT = 720;
    private const int FIRST = 0;
    private const float HALF = .5f, MINIMUM = 0f, ASPECT = (float)WIDTH / HEIGHT;

    public static PlanarPreviewCamera Create(PlanarTriggerBounds bounds, float? cameraHeight)
    {
        var world = bounds.Max - bounds.Min;
        var size = cameraHeight is {} height ? _FollowSize(world, height) : world;
        var scale = MathF.Min(WIDTH / size.X, HEIGHT / size.Y);
        var margin = (new Vector2(WIDTH, HEIGHT) - size * scale) * HALF;
        return new(bounds, size, scale, margin);
    }

    public bool Valid
    {
        get
        {
            var pixels = (Bounds.Max - Bounds.Min) * Scale;
            return Scale > MINIMUM && float.IsFinite(pixels.X) && float.IsFinite(pixels.Y);
        }
    }

    public static float LogicalScale(int width, int height) => MathF.Min(width / (float)WIDTH, height / (float)HEIGHT);

    public SDL_Rect Clip(int width = WIDTH, int height = HEIGHT)
    {
        var scale = LogicalScale(width, height);
        var offset = (new Vector2(width, height) - new Vector2(WIDTH, HEIGHT) * scale) * HALF;
        var leftTop = offset + Margin * scale;
        var rightBottom = leftTop + Size * (Scale * scale);
        var x = Math.Clamp((int)MathF.Floor(leftTop.X), FIRST, width);
        var y = Math.Clamp((int)MathF.Floor(leftTop.Y), FIRST, height);
        var right = Math.Clamp((int)MathF.Ceiling(rightBottom.X), x, width);
        var bottom = Math.Clamp((int)MathF.Ceiling(rightBottom.Y), y, height);
        return new() { x = x, y = y, w = right - x, h = bottom - y };
    }

    public PlanarPreviewFrame Follow(Vector2 focus)
    {
        var max = Vector2.Max(Bounds.Min, Bounds.Max - Size);
        var min = Vector2.Clamp(focus - Size * HALF, Bounds.Min, max);
        return new(min, Size, Scale, Margin);
    }

    private static Vector2 _FollowSize(Vector2 world, float cameraHeight)
    {
        var height = MathF.Min(world.Y, cameraHeight);
        return new(MathF.Min(world.X, height * ASPECT), height);
    }
}
