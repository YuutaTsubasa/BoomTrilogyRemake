using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CrystalToyCatalogChecks
{
    private const int FIRST = 1, COUNT = 61, ZERO = 0;
    private const uint HEADER = 2573315508, INFO = 2663409651;
    private const string TOY = "Toy", ID = "Id", MODEL = "Levels/Frontend/Toys/Test/All_Combined.asan.cooked", INVALID = "../All_Combined.asan.cooked";
    private const string TWO_DIGITS = "D2", ISLAND = "Island", NODE = "Node", HOUSE = "House", TYPE = "HouseType", SHOP = "QNCToyShop", OTHER = "Other";
    private const string NAME = "Name", DESC = "Desc", FILE = "File", FILE_JP = "FileJP", ROOM = "Room", TOWN = "Town", TITLE = "$Title", DETAILS = "$Details";

    [TestMethod]
    public void ReadsSavedToyOrderAndOnlyShopsInsideTheOwningIsland()
    {
        var catalog = CrystalToyCatalog.Read(_Map(MODEL), t => t);
        Assert.AreEqual(COUNT, catalog.Toys.Length);
        Assert.AreEqual(_Id(COUNT), catalog.Toys[^FIRST].Id);
        Assert.AreEqual(MODEL, catalog.Toys[ZERO].JapaneseModel);
        Assert.IsNull(catalog.Toys[^FIRST].JapaneseModel);
        var options = new System.Text.Json.JsonSerializerOptions
        {
            RespectRequiredConstructorParameters = true,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };
        var toy = catalog.Toys[^FIRST];
        Assert.AreEqual(toy, System.Text.Json.JsonSerializer.Deserialize<CrystalToy>(System.Text.Json.JsonSerializer.Serialize(toy, options), options));
        Assert.AreEqual(new CrystalToyShopLocation(TOWN, ROOM, TITLE, DETAILS), catalog.Shops.Single());
    }

    [TestMethod]
    public void RejectsUnsafeModelPathsUnresolvedTranslationsAndChangedSaveOrder()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => CrystalToyCatalog.Read(_Map(INVALID), t => t));
        Assert.ThrowsExactly<InvalidDataException>(() => CrystalToyCatalog.Read(_Map(MODEL), t => string.Empty));
        Assert.ThrowsExactly<InvalidDataException>(() => CrystalToyCatalog.Read(_Map(MODEL).Reverse(), t => t));
    }

    private static HandheldScriptNode[] _Map(string model)
    {
        var toys = Enumerable.Range(FIRST, COUNT).Select(i => new HandheldScriptNode(_Hash(TOY),
            [_Text(ID, _Id(i)), _Text(NAME, TITLE), _Text(DESC, DETAILS), _Text(FILE, model),
                .. i == FIRST ? new[] { _Text(FILE_JP, MODEL) } : []], []));
        return [.. toys, new(_Hash(ISLAND), [_Text(ID, TOWN)], [Location(SHOP), Location(OTHER)])];

        static HandheldScriptNode Location(string kind) => new(_Hash(NODE), [_Text(ID, ROOM), new(HEADER, [], TITLE), new(INFO, [], DETAILS)],
            [new(_Hash(HOUSE), [_Text(TYPE, kind)], [])]);
    }

    private static string _Id(int i) => TOY + i.ToString(TWO_DIGITS, System.Globalization.CultureInfo.InvariantCulture);
    private static uint _Hash(string key) => HandheldNameHash.Compute(key);
    private static HandheldScriptAttribute _Text(string key, string text) => new(_Hash(key), [], text);
}
