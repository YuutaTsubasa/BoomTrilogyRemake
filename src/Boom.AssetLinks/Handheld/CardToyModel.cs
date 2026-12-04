using System.Buffers.Binary;
using Boom.Remake.Images;

namespace Boom.Remake.Assets.Handheld;

internal sealed record CardToyModel(HandheldGeometryInstance Root, HandheldMesh Mesh, Dictionary<uint, HandheldMaterialHeader> Materials,
    Dictionary<uint, byte[]> Textures)
{
    private const string OBJECT = "GINS", INSTANCE = "GINH", STATIC = "STATIC_", GEO = "GEOB", MESH = "MESH", MAT = "MATL", MTLH = "MTLH";
    private const string TEX = "TEXR", TXRH = "TXRH", IMAGE = "T3DS";
    private const int ID_OFFSET = 1, WORD = sizeof(uint), EMPTY = 0, TRIANGLE = 3;

    public static CardToyModel Read(Stream source, long length, string name)
    {
        var directory = new HandheldArchiveDirectory(source, length);
        var roots = directory.World().Where(c => c.Tag == OBJECT).Select(c => HandheldGeometryInstance.Read(Bytes(directory.Child(c, INSTANCE))))
            .Where(i => i.Name == STATIC + name).ToArray();
        if (roots is not [var root])
            throw new InvalidDataException($"Expected the root geometry instance of {name}.");

        var assets = directory.Assets().ToLookup(c => c.Tag);
        var definitions = assets[GEO].Select(c => HandheldGeometry.Read(Chunk(c))).OfType<HandheldGeometry>().Where(g => g.Id == root.Definition).ToArray();
        if (definitions is not [var definition])
            throw new InvalidDataException($"Missing or ambiguous geometry for {name}.");

        var meshes = assets[MESH].Select(c => HandheldMesh.Read(Chunk(c))).Where(m => m.Id == definition.Mesh).ToArray();
        if (meshes is not [var mesh])
            throw new InvalidDataException($"Missing or ambiguous mesh for {name}.");

        var materials = assets[MAT].Select(c => HandheldMaterialHeader.Read(Bytes(directory.Child(c, MTLH)))).ToDictionary(m => m.Id);
        if (mesh.Parts.Any(p => !materials.ContainsKey(p.Material)))
            throw new InvalidDataException($"Unresolved toy material in {name}.");

        var visible = mesh.Parts.Where(p => p.Indices.Length != EMPTY && !materials[p.Material].Hidden).ToArray();
        if (visible.Length == EMPTY)
            throw new InvalidDataException($"The toy model {name} has no visible primitives.");

        if (visible.Any(p => p.Indices.Length % TRIANGLE != EMPTY))
            throw new InvalidDataException($"Incomplete triangle in toy model {name}.");

        var images = assets[TEX].ToDictionary(c => _TextureId(Bytes(directory.Child(c, TXRH))), c => directory.Child(c, IMAGE));
        var used = visible.Select(p => materials[p.Material].DiffuseId).Where(id => id != EMPTY).Distinct();
        return new(root, mesh with { Parts = visible }, materials, used.ToDictionary(id => id, Png));

        HandheldCookedChunk Chunk(HandheldChunkRegion region) => new(region.Tag, Bytes(region));

        byte[] Bytes(HandheldChunkRegion region)
        {
            if (region.Bytes > Array.MaxLength)
                throw new InvalidDataException($"Handheld model chunk {region.Tag} exceeds the maximum buffer length.");

            source.Position = region.Offset;
            var bytes = new byte[(int)region.Bytes];
            source.ReadExactly(bytes);
            return bytes;
        }

        byte[] Png(uint id)
        {
            if (!images.TryGetValue(id, out var image))
                throw new InvalidDataException($"Missing diffuse texture for toy {name}.");

            source.Position = image.Offset;
            return PngImage.Encode(CtpkTexture.Decode(source, image.Bytes));
        }
    }

    private static uint _TextureId(ReadOnlySpan<byte> header) => header.Length >= ID_OFFSET + WORD
        ? BinaryPrimitives.ReadUInt32LittleEndian(header[ID_OFFSET..]) : throw new InvalidDataException("Truncated handheld texture header.");
}
