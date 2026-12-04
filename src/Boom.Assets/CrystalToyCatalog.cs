namespace Boom.Remake.Assets;

public sealed record CrystalToy(string Id, string Name, string Description, string Model, string? JapaneseModel = null);
public sealed record CrystalToyShopLocation(string Island, string Node, string Name, string Description);
public sealed record CrystalToyCatalog(CrystalToy[] Toys, CrystalToyShopLocation[] Shops)
{
    private const string TOY = "Toy", ISLAND = "Island", NODE = "Node", HOUSE = "House", HOUSE_TYPE = "HouseType", SHOP = "QNCToyShop";
    private const string ID = "Id", NAME = "Name", DESC = "Desc", FILE = "File", FILE_JP = "FileJP";
    private const string MODEL_ROOT = "Levels/Frontend/Toys/", MODEL_FILE = "/All_Combined.asan.cooked", TWO_DIGITS = "D2";
    private const uint SHOP_TITLE = 2573315508, SHOP_DESCRIPTION = 2663409651;
    private const int EMPTY = 0, FIRST = 1, TOYS = 61;

    public static CrystalToyCatalog Read(IEnumerable<HandheldScriptNode> roots, Func<string, string> translate)
    {
        var nodes = roots.SelectMany(root => root.Descendants().Prepend(root)).ToArray();
        var toys = nodes.Where(n => n.Kind == HandheldNameHash.Compute(TOY)).Select((row, index) =>
        {
            var id = _Field(row, ID);
            if (id != TOY + (index + FIRST).ToString(TWO_DIGITS, System.Globalization.CultureInfo.InvariantCulture))
                throw new InvalidDataException("Shattered Crystal toy IDs must follow the saved collection order.");

            var alternative = row.Attribute(FILE_JP)?.Text;
            return new CrystalToy(id, Localize(_Field(row, NAME)), Localize(_Field(row, DESC)),
                _Model(_Field(row, FILE)), alternative == null ? null : _Model(alternative));
        }).ToArray();
        if (toys.Length != TOYS)
            throw new InvalidDataException("Incomplete Shattered Crystal toy catalog.");

        var shops = nodes.Where(n => n.Kind == HandheldNameHash.Compute(ISLAND))
            .SelectMany(island => island.Children.Where(n => n.Kind == HandheldNameHash.Compute(NODE)
                && n.Children.Any(h => h.Kind == HandheldNameHash.Compute(HOUSE) && h.Attribute(HOUSE_TYPE)?.Text == SHOP))
                .Select(n => new CrystalToyShopLocation(_Field(island, ID), _Field(n, ID),
                    Localize(n.Attributes.FirstOrDefault(a => a.Key == SHOP_TITLE)?.Text),
                    Localize(n.Attributes.FirstOrDefault(a => a.Key == SHOP_DESCRIPTION)?.Text)))).ToArray();
        if (shops.Length == EMPTY || shops.DistinctBy(s => (s.Island, s.Node)).Count() != shops.Length)
            throw new InvalidDataException("Missing or duplicate Shattered Crystal toy shop location.");

        return new(toys, shops);

        string Localize(string? token) => token != null && translate(token) is { Length: > EMPTY } text ? text
            : throw new InvalidDataException("Missing Shattered Crystal toy shop text.");
    }

    private static string _Field(HandheldScriptNode node, string key) => node.Attribute(key)?.Text is { Length: > EMPTY } text ? text
        : throw new InvalidDataException($"Missing toy catalog field {key}.");

    private static string _Model(string path) => RecipePath.IsEntry(path) && path.StartsWith(MODEL_ROOT, StringComparison.Ordinal)
        && path.EndsWith(MODEL_FILE, StringComparison.Ordinal) ? path : throw new InvalidDataException("Invalid toy model path.");
}
