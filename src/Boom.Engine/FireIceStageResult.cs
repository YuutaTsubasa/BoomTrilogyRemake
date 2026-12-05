using System.Collections.Immutable;

namespace Boom.Remake.Engine;

public readonly record struct FireIceStageResult(int MostRings, long FastestTicks, ImmutableHashSet<string> PaintingPods)
{
    private const int ZERO = 0;

    public static FireIceStageResult Finish(FireIceStageResult? previous, int rings, long ticks, string? paintingPod)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rings);
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        var pods = previous?.PaintingPods ?? ImmutableHashSet<string>.Empty;
        var bestTime = previous?.FastestTicks ?? ZERO;
        if (ticks > ZERO && (bestTime == ZERO || ticks < bestTime))
            bestTime = ticks;

        return new(Math.Max(previous?.MostRings ?? ZERO, rings), bestTime, paintingPod == null ? pods : pods.Add(paintingPod));
    }
}
