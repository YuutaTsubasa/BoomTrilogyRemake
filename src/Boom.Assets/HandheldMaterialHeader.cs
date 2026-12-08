using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Boom.Remake.IO;

namespace Boom.Remake.Assets;

public readonly record struct HandheldMaterialHeader(uint Id, uint DiffuseId, Vector4 Tint, bool Hidden, bool Lit, byte BlendMode, byte CullMode)
{
    private const int DIFFUSE_ID = 1, MATERIAL_ID = 65, NAME = MATERIAL_ID + sizeof(uint), NAME_BYTES = 32;
    private const int BLEND = NAME + NAME_BYTES, CULL = BLEND + sizeof(byte), FLAGS = CULL + sizeof(byte), COLOR = BLEND + sizeof(uint);
    private const int RED = COLOR, GREEN = RED + 1, BLUE = GREEN + 1, ALPHA = BLUE + 1;
    private const int WRITE_START = 0, WRITE_BITS = 2, NO_WRITE = 0, VOLUME_WRITE = 1, LIGHTING_BIT = 4;
    private const byte UNBLENDED = 0, DEFAULT_CULL = 0, TRANSLUCENT = 2, ADDITIVE = 3;
    private const uint NO_TEXTURE = 0;
    private const byte NAME_TERMINATOR = 0;
    private const int NOT_FOUND = -1;
    private const string INVISIBLE = "Invis", MISSPELLED_INVISIBLE = "Invsible", NODES = "Nodes";

    public const int ID_BYTES = MATERIAL_ID + sizeof(uint), BYTES = ALPHA + 1;

    public bool UsesOpaquePass => BlendMode == UNBLENDED && CullMode == DEFAULT_CULL;
    public bool Additive => BlendMode == ADDITIVE;
    public bool AlphaBlend => BlendMode is TRANSLUCENT or ADDITIVE;

    public static uint ReadId(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < ID_BYTES)
            throw new InvalidDataException("Truncated handheld material ID.");

        return BinaryPrimitives.ReadUInt32LittleEndian(bytes[MATERIAL_ID..]);
    }

    internal static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= NAME_BYTES && name == name.Trim()
        && name.All(char.IsAscii) && !name.Any(char.IsControl);

    public static HandheldMaterialHeader Read(ReadOnlySpan<byte> bytes, IReadOnlySet<string>? hiddenTranslucentVolumes = null)
    {
        if (bytes.Length < BYTES)
            throw new InvalidDataException("Truncated handheld material header.");

        var id = ReadId(bytes);
        var diffuse = BinaryPrimitives.ReadUInt32LittleEndian(bytes[DIFFUSE_ID..]);
        var flags = bytes[FLAGS];
        var write = BitHelper.GetBits(flags, WRITE_START, WRITE_BITS);
        var field = bytes.Slice(NAME, NAME_BYTES);
        var end = field.IndexOf(NAME_TERMINATOR);
        var name = Encoding.ASCII.GetString(end == NOT_FOUND ? field : field[..end]);
        var blend = bytes[BLEND];
        var hidden = write == NO_WRITE || write == VOLUME_WRITE && _HiddenVolume(name, blend, hiddenTranslucentVolumes)
            || diffuse == NO_TEXTURE && name.EndsWith(NODES, StringComparison.OrdinalIgnoreCase);
        var tint = new Vector4(bytes[RED], bytes[GREEN], bytes[BLUE], bytes[ALPHA]) / byte.MaxValue;
        return new(id, diffuse, tint, hidden, BitHelper.GetBit(flags, LIGHTING_BIT), blend, bytes[CULL]);
    }

    private static bool _HiddenVolume(string name, byte blend, IReadOnlySet<string>? hiddenTranslucentVolumes) =>
        name.Contains(INVISIBLE, StringComparison.OrdinalIgnoreCase)
        || name.Contains(MISSPELLED_INVISIBLE, StringComparison.OrdinalIgnoreCase)
        || blend == TRANSLUCENT && hiddenTranslucentVolumes?.Contains(name) == true;
}
