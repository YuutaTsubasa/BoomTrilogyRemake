namespace Boom.Remake.Assets;

internal static class MovieCaptionRecipe
{
    private const string SC = "/Scripts/Movies/MOV_Intro.xmb", FI = "/Scripts/Movies/MOV01_FireIceIntro.xmb";
    private const string EN = "English", FR = "French", DE = "German", IT = "Italian", JA = "Japanese", ES = "Spanish";
    private const string DIRECTORY = "/GUI/Strings_", EXTENSION = ".str";

    public static void Validate(AssetLink link)
    {
        if ((link.Game, link.Source) is not ((Game.Sc, SC) or (Game.Fi, FI)) || link.Format != AssetFormat.Json)
            throw new InvalidDataException("Movie captions require the opening movie script for the selected handheld game and JSON output.");

        if (link.Parameters.Selector is not (EN or FR or DE or IT or JA or ES))
            throw new InvalidDataException("The movie captions selector must name a supported strings table language.");
    }

    public static string Strings(AssetLink link) => DIRECTORY + link.Parameters.Selector + EXTENSION;
}
