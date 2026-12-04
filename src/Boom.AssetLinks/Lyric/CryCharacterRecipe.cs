using System.Text.Json;

namespace Boom.Remake.Assets.Lyric;

internal readonly record struct CryCharacterRecipe(string Archive, string Name, string Model, string Database)
{
    private const string SONIC = "Sonic", TAILS = "Tails", KNUCKLES = "Knuckles", AMY = "Amy";
    private const string HERO = "objects/characters/1_heroes/{0}/{0}.chr", OBJECTS = "objects/", ANIMATIONS = "animations/", DBA = ".dba";

    public static CryCharacterRecipe Read(Stream recipe)
    {
        var link = JsonSerializer.Deserialize<AssetLink>(recipe, AssetLink.JSON);
        link.Validate();
        var selector = link.Parameters.Selector;
        var model = (link.Game, link.Kind, selector) switch
        {
            (Game.Rol, AssetKind.Hero, SONIC or TAILS or KNUCKLES or AMY) => string.Format(HERO, selector.ToLowerInvariant()),
            (Game.Rol, AssetKind.Character, not null) => selector,
            _ => throw new InvalidDataException($"Expected a Wii U character GLB recipe: {link.Id}.")
        };
        var name = link.Kind == AssetKind.Hero ? selector! : Path.GetFileNameWithoutExtension(model);
        var database = Path.ChangeExtension(ANIMATIONS + model[OBJECTS.Length..], DBA);
        return new(link.Source, name, model, database);
    }
}
