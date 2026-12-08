using System.Buffers.Binary;
using Boom.Remake.Images;

namespace Boom.Remake.Assets.Handheld;

internal readonly record struct AsanSceneMaterials(
    IReadOnlyDictionary<uint, HandheldMaterialHeader> Headers,
    IReadOnlyDictionary<uint, RgbaImage> Textures)
{
    private const string MATERIAL = "MATL", MATERIAL_INFO = "MTLH", TEXTURE = "TEXR", TEXTURE_INFO = "TXRH", IMAGE = "T3DS";
    private const int EMPTY = 0, MATCH_LIMIT = 2, TEXTURE_ID_OFFSET = 1, ID_BYTES = sizeof(uint);
    private const uint NO_TEXTURE = 0;

    public static AsanSceneMaterials Read(Stream source, long length, IEnumerable<HandheldMesh> meshes, IReadOnlySet<string>? hiddenTranslucentVolumes)
    {
        var ids = meshes.SelectMany(mesh => mesh.Parts).Where(part => part.Indices.Length > EMPTY)
            .Select(part => part.Material).ToHashSet();
        if (ids.Count == EMPTY)
            return new(new Dictionary<uint, HandheldMaterialHeader>(), new Dictionary<uint, RgbaImage>());

        var directory = new HandheldArchiveDirectory(source, length);
        var blocks = directory.Assets().ToLookup(region => region.Tag);
        var materials = blocks[MATERIAL].Select(block => directory.Child(block, MATERIAL_INFO))
            .ToLookup(region => _MaterialId(source, region));
        var headers = ids.ToDictionary(id => id, id => _Material(source, _Unique(materials[id], MATERIAL, id), hiddenTranslucentVolumes));
        var textures = _Textures(source, directory, blocks[TEXTURE], headers.Values);
        return new(headers, textures);
    }

    private static Dictionary<uint, RgbaImage> _Textures(Stream source, HandheldArchiveDirectory directory,
        IEnumerable<HandheldChunkRegion> blocks, IEnumerable<HandheldMaterialHeader> materials)
    {
        var ids = materials.Where(header => !header.Hidden && header.DiffuseId != NO_TEXTURE)
            .Select(header => header.DiffuseId).Distinct().ToArray();
        if (ids.Length == EMPTY)
            return [];

        var textures = blocks.ToLookup(block => _TextureId(source, directory.Child(block, TEXTURE_INFO)));
        return ids.ToDictionary(id => id, id =>
        {
            var block = _Unique(textures[id], TEXTURE, id);
            var image = directory.Child(block, IMAGE);
            source.Position = image.Offset;
            return CtpkTexture.Decode(source, image.Bytes);
        });
    }

    private static uint _MaterialId(Stream source, HandheldChunkRegion region)
    {
        Span<byte> bytes = stackalloc byte[HandheldMaterialHeader.ID_BYTES];
        _Read(source, region, EMPTY, bytes);
        return HandheldMaterialHeader.ReadId(bytes);
    }

    private static HandheldMaterialHeader _Material(Stream source, HandheldChunkRegion region, IReadOnlySet<string>? hiddenTranslucentVolumes)
    {
        Span<byte> bytes = stackalloc byte[HandheldMaterialHeader.BYTES];
        _Read(source, region, EMPTY, bytes);
        return HandheldMaterialHeader.Read(bytes, hiddenTranslucentVolumes);
    }

    private static uint _TextureId(Stream source, HandheldChunkRegion region)
    {
        Span<byte> bytes = stackalloc byte[ID_BYTES];
        _Read(source, region, TEXTURE_ID_OFFSET, bytes);
        return BinaryPrimitives.ReadUInt32LittleEndian(bytes);
    }

    private static void _Read(Stream source, HandheldChunkRegion region, int offset, Span<byte> bytes)
    {
        if (region.Bytes - offset < bytes.Length)
            throw new InvalidDataException($"Truncated ASAN {region.Tag} header.");

        source.Position = region.Offset + offset;
        source.ReadExactly(bytes);
    }

    private static T _Unique<T>(IEnumerable<T> candidates, string tag, uint id) =>
        candidates.Take(MATCH_LIMIT).ToArray() is [var match] ? match : throw new InvalidDataException($"Expected one ASAN {tag} with ID {id}.");
}
