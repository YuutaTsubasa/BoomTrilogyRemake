using System.Xml.Linq;
using Boom.Remake.Assets.WiiU;

namespace Boom.Remake.Assets.Lyric;

public static class LyricHeroCook
{
    private const string GLOBAL = "/content/Sonic_Crytek/global_textures.wiiu.stream", HEROES = "/content/Sonic_Crytek/heroes.wiiu.stream";
    private const int FIRST = 0;

    public static void Bake(Stream recipe, Func<string, ReadOnlyMemory<byte>> readDiscFile, Func<LyricDiffuseImage, ReadOnlyMemory<byte>> png, Stream output,
        Action<string>? missingMaterial = null)
    {
        var link = CryCharacterRecipe.Read(recipe);
        var archives = new[] { link.Archive, GLOBAL, HEROES }.Select(path => new Lazy<Dictionary<string, CryArchiveEntry>>(() =>
            CryArchive.DefaultAssets(CryArchive.Read(readDiscFile(path))).ToDictionary(e => e.Name, StringComparer.OrdinalIgnoreCase))).ToArray();
        var materials = new CryMaterialSlots(link.Model, Material, Read, missingMaterial);
        using var bind = new MemoryStream();
        LyricBindRig.Write(link.Name, Required(link.Model), materials.Resolve, png, bind);
        LyricMotionCook.Write(output, bind.GetBuffer().AsMemory(FIRST, checked((int)bind.Length)), Required(link.Database), link.Name);

        ReadOnlyMemory<byte>? Read(string path) => archives.Select(a => a.Value.TryGetValue(path, out var entry) ? (CryArchiveEntry?)entry : null).FirstOrDefault(e => e != null)?.Decode();
        ReadOnlyMemory<byte> Required(string path) => Read(path) ?? throw new InvalidDataException($"Missing Wii U hero asset {path}.");

        XElement? Material(string path)
        {
            if (Read(path) is not {} blob)
                return null;

            using var stream = new MemoryStream(blob.ToArray(), writable: false);
            return CryMissionDocument.Read(stream).Root;
        }
    }
}
