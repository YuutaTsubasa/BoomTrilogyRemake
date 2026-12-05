using System.Xml.Linq;

namespace Boom.Remake.Assets.Lyric;

internal sealed class CryClimbableSlots(Func<string, ReadOnlyMemory<byte>?> read)
{
    public const string CLIMBABLE = "mat_brb_climbable";
    private const string MTL = ".mtl", SUBS = "SubMaterials", MATERIAL = "Material", SURFACE = "SurfaceType";
    private const char BACKSLASH = '\\',SLASH = '/';
    private const int UNSET = 0;
    private readonly Dictionary<string, bool[]?> _files = new(StringComparer.OrdinalIgnoreCase);

    public bool Climbable(string model, CryCollisionShape shape, int face)
    {
        var slot = shape.FaceSlots is {} slots && slots[face] >= UNSET ? slots[face] : shape.DefaultSlot;
        var flags = _Flags(model, shape.Material);
        return (uint)slot < flags.Length && flags[slot];
    }

    private bool[] _Flags(string model, string material)
    {
        var name = material.Replace(BACKSLASH, SLASH);
        if (name.Length == UNSET)
            return [];

        var path = name.EndsWith(MTL, StringComparison.OrdinalIgnoreCase) ? name : name + MTL;
        var directory = Path.GetDirectoryName(model)?.Replace(BACKSLASH, SLASH);
        return _File(path) ?? (directory == null ? null : _File(directory + SLASH + path)) ?? [];
    }

    private bool[]? _File(string path)
    {
        if (_files.TryGetValue(path, out var cached))
            return cached;

        var root = read(path) is {} data ? CryMissionDocument.Read(new MemoryStream(data.ToArray(), false)).Root : null;
        bool[]? flags = root == null ? null : [.. (root.Element(SUBS)?.Elements(MATERIAL) ?? [root])
            .Select(entry => string.Equals((string?)entry.Attribute(SURFACE), CLIMBABLE, StringComparison.OrdinalIgnoreCase))];
        _files.Add(path, flags);
        return flags;
    }
}
