using System.Xml.Linq;

namespace Boom.Remake.Assets.Lyric;

internal sealed class CryClimbableSlots(Func<string, ReadOnlyMemory<byte>?> read)
{
    public const string CLIMBABLE = "mat_brb_climbable";
    private const string MTL = ".mtl", SUBS = "SubMaterials", MATERIAL = "Material", SURFACE = "SurfaceType";
    private const char BACKSLASH = '\\',SLASH = '/';
    private const int UNSET = 0;
    private readonly Dictionary<string, bool[]> _materials = new(StringComparer.OrdinalIgnoreCase);

    public bool Climbable(string model, CryCollisionShape shape, int face)
    {
        var slot = shape.FaceSlots is {} slots && slots[face] >= UNSET ? slots[face] : shape.DefaultSlot;
        var flags = _Flags(model, shape.Material);
        return (uint)slot < flags.Length && flags[slot];
    }

    private bool[] _Flags(string model, string material)
    {
        var name = material.Replace(BACKSLASH, SLASH);
        if (_materials.TryGetValue(name, out var flags))
            return flags;

        var path = name.EndsWith(MTL, StringComparison.OrdinalIgnoreCase) ? name : name + MTL;
        var directory = Path.GetDirectoryName(model)?.Replace(BACKSLASH, SLASH);
        var bytes = name.Length == UNSET ? null : read(path) ?? (directory == null ? null : read(directory + SLASH + path));
        var root = bytes is {} data ? CryMissionDocument.Read(new MemoryStream(data.ToArray(), false)).Root : null;
        flags = root == null ? [] : [.. (root.Element(SUBS)?.Elements(MATERIAL) ?? [root])
            .Select(entry => string.Equals((string?)entry.Attribute(SURFACE), CLIMBABLE, StringComparison.OrdinalIgnoreCase))];
        _materials.Add(name, flags);
        return flags;
    }
}
