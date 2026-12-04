namespace Boom.Remake.Assets;

public sealed class LyricPartyAssets(Func<string, byte[]?> readGlb)
{
    private const string ID_PREFIX = "rol.model.", HEROES = "objects/characters/1_heroes/", SEPARATOR = "/", SKIN = ".chr";
    private static readonly string[] NAMES = ["Sonic", "Tails", "Knuckles", "Amy"];
    private static string _ModelPath(string name) => HEROES + name + SEPARATOR + name + SKIN;
    private readonly Dictionary<string, Lazy<LyricHeroAsset?>> _models = NAMES.ToDictionary(
        name => _ModelPath(name.ToLowerInvariant()),
        name => new Lazy<LyricHeroAsset?>(() => readGlb(ID_PREFIX + name.ToLowerInvariant()) is {} glb ? LyricHeroAsset.Read(name, glb) : null),
        StringComparer.OrdinalIgnoreCase);

    public IEnumerable<string> ModelPaths => _models.Keys;
    public LyricHeroAsset? Find(string modelPath) => _models.GetValueOrDefault(modelPath)?.Value;
}
