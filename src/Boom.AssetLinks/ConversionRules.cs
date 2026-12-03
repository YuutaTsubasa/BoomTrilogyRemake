namespace Boom.Remake.Assets;

internal static class ConversionRules
{
    private const int MIN_SCALE = 1, MAX_SCALE = 4, MIN_KBPS = 64, MAX_KBPS = 320;

    public static void Validate(AssetLink link)
    {
        var p = link.Parameters;
        var select = !string.IsNullOrWhiteSpace(p.Selector);
        var plain = p.Filter == null && p.Scale == null;
        var ext = Path.GetExtension(link.Source).ToLowerInvariant();
        var valid = link.Kind switch
        {
            "image" => link.Format == "png" && p.Selector == null && p.Kbps == null && ext is ".tga" or ".bmp" or ".png" or ".jpg"
                && p.Scale is null or >= MIN_SCALE and <= MAX_SCALE && p.Filter is null or "nearest" or "bilinear" or "bicubic" or "lanczos",
            "sample" => select && plain && ext is ".fsb" or ".awb" or ".acb" or ".fev" && (link.Format == "wav" && p.Kbps == null
                || link.Format == "mp3" && p.Kbps is null or >= MIN_KBPS and <= MAX_KBPS),
            "texture" => link.Format == "png" && select && plain && p.Kbps == null
                && (link.Game == "rol" ? link.Source.EndsWith(".wiiu.stream", StringComparison.Ordinal)
                    && p.Selector!.EndsWith(".dds", StringComparison.Ordinal) && !p.Selector.Contains('\\')
                    && p.Selector.Split('/').All(s => s.Length > default(int) && s is not ("." or ".."))
                    : link.Source.EndsWith(".asan.cooked", StringComparison.Ordinal)
                    && p.Selector!.EndsWith(".tga", StringComparison.OrdinalIgnoreCase)
                    && !p.Selector.Contains('/') && !p.Selector.Contains('\\')),
            "camera" => link.Game is "sc" or "fi" && select && plain && p.Kbps == null && link.Format == "json"
                && link.Source.StartsWith("/Levels/", StringComparison.Ordinal)
                && link.Source.EndsWith("/All_Combined.asan.cooked", StringComparison.Ordinal),
            "particle" => link.Game == "rol" && link.Format == "xml" && select && plain && p.Kbps == null
                && link.Source.EndsWith(".wiiu.stream", StringComparison.Ordinal)
                && p.Entry != null && p.Entry.EndsWith(".xml", StringComparison.Ordinal)
                && !p.Entry.Contains('\\') && !p.Entry.Contains(':')
                && p.Entry.Split('/').All(s => s.Length > default(int) && s is not ("." or "..")),
            "hero" or "scene" => plain && p.Kbps == null && link.Format == "glb" && (link.Kind == "hero" ? select : p.Selector == null)
                && (link.Game == "rol" ? link.Source.StartsWith("/content/Sonic_Crytek/Levels/", StringComparison.Ordinal) && link.Source.EndsWith(".wiiu.stream", StringComparison.Ordinal)
                    : link.Source.StartsWith("/Levels/", StringComparison.Ordinal) && link.Source.EndsWith("/All_Combined.asan.cooked", StringComparison.Ordinal)),
            _ => false
        };
        if (valid && (link.Kind == "particle" || p.Entry == null))
            return;
        throw new InvalidDataException("Unsupported conversion or parameters for " + link.Id);
    }
}
