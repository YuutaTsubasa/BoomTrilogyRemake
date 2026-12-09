using System.Numerics;
using Boom.Remake.Engine;

namespace Boom.Remake.Player;

internal readonly record struct PlanarPreviewFrame(Vector2 Min, Vector2 Size, float Scale, Vector2 Margin)
{
    public Vector2 Project(Vector2 world) => Margin + new Vector2(world.X - Min.X, Size.Y - (world.Y - Min.Y)) * Scale;
}

internal readonly record struct PlanarPreviewCamera(PlanarTriggerBounds Bounds, Vector2 Size, float Scale, Vector2 Margin)
{
    public const int WIDTH = 1280, HEIGHT = 720;
    private const float HALF = .5f, MINIMUM = 0f, ASPECT = (float)WIDTH / HEIGHT;

    public static PlanarPreviewCamera Create(PlanarTriggerBounds bounds, float? cameraHeight)
    {
        var world = bounds.Max - bounds.Min;
        var size = cameraHeight is {} height ? _FollowSize(world, height) : world;
        var scale = MathF.Min(WIDTH / size.X, HEIGHT / size.Y);
        var margin = (new Vector2(WIDTH, HEIGHT) - size * scale) * HALF;
        return new(bounds, size, scale, margin);
    }

    public bool Valid => float.IsFinite(Scale) && Scale > MINIMUM;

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
