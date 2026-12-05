namespace Boom.Remake.Assets;

public static class HandheldNameHash
{
    private const uint FACTOR = 31, SEED = 0;

    public static uint Compute(string name) => name.Aggregate(SEED, _Append);

    internal static uint ComputeAfter(string name, int prefix) => name.Skip(prefix).Aggregate(SEED, _Append);

    private static uint _Append(uint hash, char character) => unchecked(hash * FACTOR + char.ToUpperInvariant(character));
}
