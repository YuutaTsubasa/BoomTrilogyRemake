using System.Xml.Linq;
using Boom.Remake.Assets.WiiU;

namespace Boom.Remake.Assets.Lyric;

public static class LyricHeroCook
{
    private const string CHARACTER = "objects/characters/1_heroes/{0}/{0}.chr";
    private const string GLOBAL = "/content/Sonic_Crytek/global_textures.wiiu.stream", HEROES = "/content/Sonic_Crytek/heroes.wiiu.stream";
    private const int FIRST = 0;

    public static void Bake(Stream recipe, Func<string, ReadOnlyMemory<byte>> readDiscFile, Func<LyricDiffuseImage, ReadOnlyMemory<byte>> png, Stream output,
        Action<string>? missingMaterial = null)
    {
        var link = LyricMotionRecipe.ReadLink(recipe);
        var name = link.Parameters.Selector!;
        var lower = name.ToLowerInvariant();
        var model = string.Format(CHARACTER, lower);
        var database = string.Format(LyricMotionRecipe.HERO_DATABASE, lower);
        var archives = new[] { link.Source, GLOBAL, HEROES }.Select(path => new Lazy<Dictionary<string, CryArchiveEntry>>(() =>
            CryArchive.DefaultAssets(CryArchive.Read(readDiscFile(path))).ToDictionary(e => e.Name, StringComparer.OrdinalIgnoreCase))).ToArray();
        var materials = new CryMaterialSlots(model, Material, Read, missingMaterial);
        using var bind = new MemoryStream();
        LyricBindRig.Write(name, Required(model), materials.Resolve, png, bind);
        LyricMotionCook.Write(output, bind.GetBuffer().AsMemory(FIRST, checked((int)bind.Length)), Required(database), name);

        ReadOnlyMemory<byte>? Read(string path) => archives.Select(a => a.Value.GetValueOrDefault(path)).FirstOrDefault(e => e != null)?.Decode();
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
