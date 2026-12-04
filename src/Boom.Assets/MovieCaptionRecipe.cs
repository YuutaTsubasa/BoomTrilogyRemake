namespace Boom.Remake.Assets;

internal static class MovieCaptionRecipe
{
    private const string SC = "/Scripts/Movies/MOV_Intro.xmb", FI = "/Scripts/Movies/MOV01_FireIceIntro.xmb";
    private const string EN = "English", FR = "French", DE = "German", IT = "Italian", JA = "Japanese", ES = "Spanish";
    private const string DIRECTORY = "/GUI/Strings_", EXTENSION = ".str";

    private const string WII_MOVIES = "/content/Sonic_Crytek/Movies/", BINK = ".bk2";

    public static bool IsWiiMovie(AssetLink link) => link.Game == Game.Rol && link.Source.StartsWith(WII_MOVIES, StringComparison.Ordinal)
        && link.Source.EndsWith(BINK, StringComparison.OrdinalIgnoreCase);

    private const string CONTENT = "/content/Sonic_Crytek/", LOCALIZATION = "_xml.wiiu.stream";
    public static string WiiArchive(AssetLink link) => CONTENT + link.Parameters.Selector!.ToLowerInvariant() + LOCALIZATION;

    public static void Validate(AssetLink link)
    {
        if ((!IsWiiMovie(link) && (link.Game, link.Source) is not ((Game.Sc, SC) or (Game.Fi, FI))) || link.Format != AssetFormat.Json)
            throw new InvalidDataException("Movie captions require the handheld opening movie script or a Wii U Bink movie and JSON output.");

        if (link.Parameters.Selector is not (EN or FR or DE or IT or JA or ES))
            throw new InvalidDataException("The movie captions selector must name a supported strings table language.");
    }

    public static string Strings(AssetLink link) => DIRECTORY + link.Parameters.Selector + EXTENSION;
}
