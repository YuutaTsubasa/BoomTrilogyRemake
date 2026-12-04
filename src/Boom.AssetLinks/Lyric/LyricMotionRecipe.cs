using System.Text.Json;
using Boom.Remake.Assets.WiiU;

namespace Boom.Remake.Assets.Lyric;

public static class LyricMotionRecipe
{
    internal const string HERO_DATABASE = "animations/characters/1_heroes/{0}/{0}.dba";
    private const string SONIC = "Sonic", TAILS = "Tails", KNUCKLES = "Knuckles", AMY = "Amy";

    public static void Bake(Stream recipe, Func<string, ReadOnlyMemory<byte>> readDiscFile, ReadOnlyMemory<byte> bindRig, Stream output)
    {
        var link = ReadLink(recipe);
        var hero = link.Parameters.Selector!;
        var archive = CryArchive.Read(readDiscFile(link.Source));
        var name = string.Format(HERO_DATABASE, hero.ToLowerInvariant());
        var entry = CryArchive.DefaultAssets(archive).FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException($"Missing {name} in {link.Source}.");
        LyricMotionCook.Write(output, bindRig, entry.Decode(), hero);
    }

    internal static AssetLink ReadLink(Stream recipe)
    {
        var link = JsonSerializer.Deserialize<AssetLink>(recipe, AssetLink.JSON);
        link.Validate();
        if (link is not { Game: Game.Rol, Kind: AssetKind.Hero, Format: AssetFormat.Glb,
            Parameters.Selector: SONIC or TAILS or KNUCKLES or AMY })
            throw new InvalidDataException($"Expected a Wii U party hero GLB recipe: {link.Id}.");

        return link;
    }
}
