using System.Text.Json.Nodes;

namespace Boom.Checks;

internal static class AssetLinkChecks
{
    private const string SUFFIX = ".asset.json", ICON = "rol.icon";
    private static readonly string RECIPES = Path.Combine(AppContext.BaseDirectory, "recipes");
    private static readonly string APP = Path.Combine(AppContext.BaseDirectory, "Boom.AssetLinks.dll");

    public static void Run()
    {
        var valid = _Check(RECIPES);
        valid.Expect(valid.ExitCode == 0, "Public recipes should pass.");
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            var empty = _Check(temp.FullName);
            empty.Expect(empty.ExitCode == 1, "An empty directory should fail.");
            _InvalidRecipes(temp.CreateSubdirectory("invalid").FullName);
            _SchemaAndDuplicates(temp.CreateSubdirectory("schema").FullName);
            _ExtensionCase(temp.CreateSubdirectory("extensions").FullName);
            _ErrorOrder(temp.CreateSubdirectory("order").FullName);
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    private static CheckProcess _Check(string directory) => CheckProcess.Dotnet(directory, APP, directory);
    private static string _Recipe(string id) => File.ReadAllText(Path.Combine(RECIPES, id + SUFFIX));

    private static void _InvalidRecipes(string directory)
    {
        var path = Path.Combine(directory, "invalid" + SUFFIX);
        foreach (var (id, change, reason) in InvalidRecipes.Cases())
        {
            var recipe = JsonNode.Parse(_Recipe(id))!.AsObject();
            foreach (var field in JsonNode.Parse(change)!.AsObject())
                recipe[field.Key] = field.Value?.DeepClone();
            File.WriteAllText(path, recipe.ToJsonString());
            var result = _Check(directory);
            result.Expect(result.ExitCode == 1 && result.Error.Contains(Path.GetFileName(path), StringComparison.Ordinal)
                && result.Error.Contains(reason, StringComparison.OrdinalIgnoreCase), $"Expected {reason} for {id} with {change}.");
        }
    }

    private static void _SchemaAndDuplicates(string directory)
    {
        var path = Path.Combine(directory, "a" + SUFFIX);
        var original = _Recipe(ICON);
        foreach (var invalid in new[] { "null", "{}", original.Replace("\"version\":", "\"version\": 1, \"version\":") })
        {
            File.WriteAllText(path, invalid);
            var result = _Check(directory);
            result.Expect(result.ExitCode == 1, "Malformed schema should fail.");
        }
        File.WriteAllText(path, original);
        var nested = Directory.CreateDirectory(Path.Combine(directory, "sub"));
        File.WriteAllText(Path.Combine(nested.FullName, "b" + SUFFIX), original);
        var duplicate = _Check(directory);
        duplicate.Expect(duplicate.ExitCode == 1 && duplicate.Error.Contains("b.asset.json: Duplicate asset ID"), "Expected a nested duplicate.");
    }

    private static void _ExtensionCase(string directory)
    {
        foreach (var id in new[] { "rol.title.i1", "fi.title.texture-ba51df7b" })
        {
            var link = JsonNode.Parse(_Recipe(id))!;
            link["source"] = link["source"]!.GetValue<string>().ToUpperInvariant();
            var options = link["parameters"]!;
            options["selector"] = options["selector"]!.GetValue<string>().ToUpperInvariant();
            File.WriteAllText(Path.Combine(directory, id + SUFFIX), link.ToJsonString());
        }
        var result = _Check(directory);
        result.Expect(result.ExitCode == 0, "Uppercase extensions should pass.");
    }

    private static void _ErrorOrder(string directory)
    {
        File.WriteAllText(Path.Combine(directory, "c" + SUFFIX), _Recipe(ICON));
        File.WriteAllText(Path.Combine(directory, "b" + SUFFIX), _Recipe(ICON));
        File.WriteAllText(Path.Combine(directory, "a" + SUFFIX), "{}");
        var result = _Check(directory);
        var lines = result.Error.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        result.Expect(result.ExitCode == 1 && lines.Length == 2 && lines[0].Contains("a.asset.json")
            && lines[1].Contains("c.asset.json: Duplicate asset ID"), "Expected both errors in filename order.");
    }
}
