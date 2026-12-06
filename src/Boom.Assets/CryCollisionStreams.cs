namespace Boom.Remake.Assets;

internal static class CryCollisionStreams
{
    private const int DEFAULT_SLOT = -1, TRIANGLE = 3;

    public static CryCollisionShape Read(IReadOnlyDictionary<int, CryModelChunk> chunks, CryModelChunk mesh)
    {
        if (!chunks.TryGetValue(mesh.Int(CryMeshStreams.POSITIONS), out var positions))
            throw new InvalidDataException("Missing shared collision positions.");

        if (!chunks.TryGetValue(mesh.Int(CryMeshStreams.INDICES), out var indices))
            throw new InvalidDataException("Missing shared collision indices.");

        var vertices = CryMeshStreams.Vectors(positions);
        var elements = CryMeshStreams.Elements(indices);
        var source = new CryCollisionShape([..vertices], [..elements],
            Material: string.Empty, DefaultSlot: CryCollisionShape.NO_SLOT, FaceSlots: null);
        if (!chunks.TryGetValue(mesh.Int(CryMeshStreams.SUBSETS), out var subsets))
            return source;

        var slots = new int[elements.Length / TRIANGLE];
        Array.Fill(slots, DEFAULT_SLOT);
        Array.ForEach(CryMeshStreams.Ranges(subsets, elements.Length), range =>
            Array.Fill(slots, range.Material, range.Start / TRIANGLE, range.Count / TRIANGLE));
        return source with { FaceSlots = [..slots] };
    }
}
