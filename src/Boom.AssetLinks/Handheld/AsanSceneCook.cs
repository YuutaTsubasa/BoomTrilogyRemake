namespace Boom.Remake.Assets.Handheld;

internal static class AsanSceneCook
{
    private const int NONE = 0;

    public static void WriteWithDiagnostics(Stream output, string name, byte[] assets, byte[] world, string[]? hiddenTranslucentVolumes = null)
    {
        var unresolved = Write(output, name, assets, world, hiddenTranslucentVolumes);
        if (unresolved == NONE)
            return;

        Console.Error.WriteLine($"{name}: skipped {unresolved} unresolved placements.");
    }

    public static int Write(Stream output, string name, byte[] assets, byte[] world, string[]? hiddenTranslucentVolumes = null)
    {
        var placed = HandheldSceneLayout.Read(assets, world);
        var nodes = placed.Where(item => item.MeshId.HasValue)
            .Select(item => new StaticSceneNode(item.Instance.Name, item.MeshId.GetValueOrDefault(), item.Instance.Local, item.LightMask)).ToArray();
        var meshes = HandheldSceneLayout.ReadMeshes(assets, placed);
        using var source = new MemoryStream(assets);
        var hiddenVolumes = hiddenTranslucentVolumes?.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var materials = AsanSceneMaterials.Read(source, source.Length, meshes.Values, hiddenVolumes);
        StaticSceneGlb.Write(output, name, meshes, nodes, materials.Headers, materials.Textures, HandheldSceneLights.Read(world));
        return placed.Length - nodes.Length;
    }
}
