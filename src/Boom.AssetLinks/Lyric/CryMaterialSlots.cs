using System.Numerics;
using System.Xml.Linq;

namespace Boom.Remake.Assets.Lyric;

public sealed class CryMaterialSlots(string model, Func<string, XElement?> readMaterial, Func<string, ReadOnlyMemory<byte>?> readTexture,
    Action<string>? missingMaterial = null)
{
    private readonly record struct Slot(bool Visible, string? Diffuse, LyricSurface Surface);
    private const string MTL = ".mtl", DDS = ".dds", NO_DRAW = "nodraw", SHADOW = "brb_shadowonly", SUBS = "SubMaterials", MATERIAL = "Material";
    private const string SHADER = "Shader", OPACITY = "Opacity", TEXTURES = "Textures", TEXTURE = "Texture", MAP = "Map", DIFFUSE = "Diffuse", FILE = "File";
    private const char BACKSLASH = '\\', SLASH = '/';
    private const int ZERO = 0;
    private const float DEFAULT_CUTOUT = .3f;
    private static readonly LyricSurface DEFAULT = new(DEFAULT_CUTOUT, Vector2.One, Vector2.Zero, null, ZERO, null, Lit: true);
    private readonly Dictionary<string, Slot[]> _materials = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LyricDiffuseImage?> _textures = new(StringComparer.OrdinalIgnoreCase);

    public CryPart? Resolve(CryPart part)
    {
        if (part.Material.Contains(NO_DRAW, StringComparison.OrdinalIgnoreCase))
            return null;

        var material = part.Material.Replace(BACKSLASH, SLASH);
        if (!_materials.TryGetValue(material, out var slots))
        {
            var path = material.EndsWith(MTL, StringComparison.OrdinalIgnoreCase) ? material : material + MTL;
            var directory = Path.GetDirectoryName(model)?.Replace(BACKSLASH, SLASH);
            var root = readMaterial(path) ?? (directory == null ? null : readMaterial(directory + SLASH + path));
            if (root == null)
                missingMaterial?.Invoke(path);
            slots = root == null ? [] : (root.Element(SUBS)?.Elements(MATERIAL) ?? [root]).Select(_Read).ToArray();
            _materials.Add(material, slots);
        }

        Slot? slot = (uint)part.Slot < slots.Length ? slots[part.Slot] : null;
        if (slot?.Visible == false)
            return null;

        var image = slot?.Diffuse is string texture ? _Image(texture) : null;
        return part with { Surface = slot?.Surface ?? DEFAULT, DiffuseImage = image };
    }

    private LyricDiffuseImage? _Image(string texture)
    {
        if (_textures.TryGetValue(texture, out var image))
            return image;

        image = readTexture(texture) is {} bytes ? new(texture, true, bytes) : null;
        _textures.Add(texture, image);
        return image;
    }

    private static Slot _Read(XElement material)
    {
        var shader = ((string?)material.Attribute(SHADER))?.ToLowerInvariant();
        var diffuse = material.Element(TEXTURES)?.Elements(TEXTURE).FirstOrDefault(t =>
            string.Equals((string?)t.Attribute(MAP), DIFFUSE, StringComparison.OrdinalIgnoreCase));
        var file = (string?)diffuse?.Attribute(FILE);
        var visible = shader is not (NO_DRAW or SHADOW) && (float?)material.Attribute(OPACITY) != ZERO;
        return new(visible, file == null ? null : Path.ChangeExtension(file.Replace(BACKSLASH, SLASH), DDS), CryMaterialSurface.Read(material, diffuse, shader));
    }
}
