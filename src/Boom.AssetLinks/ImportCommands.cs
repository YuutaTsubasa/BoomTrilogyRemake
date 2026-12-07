using System.Text.Json;
using System.Xml;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Handheld;
using Boom.Remake.Assets.WiiU;

internal static class ImportCommands
{
    private const int SUCCESS = 0, FAILURE = 1;
    private const string INSPECT_CCI = "inspect-cci", READ_CCI = "read-cci", IMPORT_CCI = "import-cci", IMPORT_CCI_WAV = "import-cci-wav";
    private const string IMPORT_WUX = "import-wux";
    private const string INSPECT_HANDHELD_SCENE = "inspect-handheld-scene", COOK_HANDHELD_SCENE = "cook-handheld-scene";

    public static int? Run(string[] args) => args switch
    {
        [INSPECT_CCI, var card] => _Report(card, () => _InspectCard(card)),
        [READ_CCI, var card, var entry] => _Report(card, () => _ReadCard(card, entry)),
        [INSPECT_HANDHELD_SCENE, var assets, var world] => _InspectHandheldScene(assets, world),
        [COOK_HANDHELD_SCENE, var assets, var world, var name] => _Report(COOK_HANDHELD_SCENE, () => _CookHandheldScene(assets, world, name)),
        [(IMPORT_CCI or IMPORT_CCI_WAV) and var command, var card, var recipe, var directory] => _ImportCard(card, recipe, directory, waveOnly: command == IMPORT_CCI_WAV),
        [IMPORT_WUX, var image, var discKey, var commonKey, var recipe, var directory] =>
            _Report(recipe, () => WudMediaImport.Run(image, discKey, commonKey, recipe, directory)),
        [AcbCommand.LIST, var path] => _Report(path, () => AcbCommand.List(path)),
        [INSPECT_CCI or READ_CCI or IMPORT_CCI or IMPORT_CCI_WAV or IMPORT_WUX or INSPECT_HANDHELD_SCENE or COOK_HANDHELD_SCENE, ..] => Usage(),
        _ => null
    };

    public static int Usage()
    {
        Console.Error.WriteLine("3DS card: inspect-cci <image> | read-cci <image> <asset path> | import-cci[-wav] <image> <recipe> <output directory>");
        Console.Error.WriteLine("Scene references: inspect-handheld-scene <assets archive> <world archive>");
        Console.Error.WriteLine("Scene bake: cook-handheld-scene <assets archive> <world archive> <scene name> (writes GLB to stdout)");
        Console.Error.WriteLine("Wii U media import: import-wux <image> <disc key file> <common key file> <texture, music or campaign metadata recipe> <output directory>");
        return FAILURE;
    }

    private static void _InspectCard(string path)
    {
        using var card = File.OpenRead(path);
        var rom = CardRomFs.Read(card);
        Console.WriteLine($"3DS product {rom.ProductCode}, RomFS at {rom.Offset}, {rom.Length} bytes.");
    }

    private static void _ReadCard(string path, string entry)
    {
        using var reader = new CardAssetReader(path);
        using var output = Console.OpenStandardOutput();
        reader.CopyTo(entry, output);
    }

    private static int _InspectHandheldScene(string assets, string world)
    {
        byte[] assetBytes = [], worldBytes = [];
        if (_Report(assets, () => assetBytes = File.ReadAllBytes(assets)) == FAILURE
            || _Report(world, () => worldBytes = File.ReadAllBytes(world)) == FAILURE)
            return FAILURE;

        return _Report(INSPECT_HANDHELD_SCENE, () =>
        {
            var placed = HandheldSceneLayout.Read(assetBytes, worldBytes);
            var resolved = placed.Count(item => item.MeshId.HasValue);
            var meshes = HandheldSceneLayout.ReadMeshes(assetBytes, placed);
            Console.WriteLine($"Placed: {placed.Length}, resolved mesh IDs: {resolved}, unresolved: {placed.Length - resolved}, decoded meshes: {meshes.Count}.");
        });
    }

    private static void _CookHandheldScene(string assets, string world, string name)
    {
        using var output = Console.OpenStandardOutput();
        var unresolved = AsanSceneCook.Write(output, name, File.ReadAllBytes(assets), File.ReadAllBytes(world));
        if (unresolved == SUCCESS)
            return;

        Console.Error.WriteLine($"{name}: skipped {unresolved} unresolved placements.");
    }

    private static int _ImportCard(string card, string recipe, string directory, bool waveOnly)
    {
        AssetLink link = default;
        if (_Report(recipe, () => link = CardMediaImport.Recipe(recipe, waveOnly)) == FAILURE)
            return FAILURE;

        Action<Stream>? write = null;
        if (_Report(card, () => write = CardMediaImport.Read(card, link)) == FAILURE)
            return FAILURE;

        return _Report(directory, () => ImportedAsset.Write(directory, link, write!, card, recipe));
    }

    private static int _Report(string source, Action action)
    {
        try
        {
            action();
            return SUCCESS;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or XmlException)
        {
            Console.Error.WriteLine($"{source}: {ex.Message}");
            return FAILURE;
        }
    }
}
