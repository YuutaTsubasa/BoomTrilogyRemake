namespace Boom.Remake.Assets;

internal static class TitleLayer
{
    private const string CRYSTAL = "/Levels/Frontend/Map/All_Combined.asan.cooked", FIRE = "/Levels/WorldMap/Frontend/All_Combined.asan.cooked";
    private const string MOVIE = "/content/Sonic_Crytek/Movies/UI/start_press_a_view_bg.bk2", ATLASES = "/content/Sonic_Crytek/frontend.wiiu.stream";
    private const string CAMERA = "Cutscene_TitleScreen_CameraCycle", LOGO = "STATIC_TitleHandleEN", FILES = "STATIC_Start";
    private const string FRAME = "title-background", LYRIC_LOGO = "title-logo";
    private const int FIRST_MILLISECOND = 0;

    public static void ValidateMotion(AssetLink link)
    {
        if (link.Format != AssetFormat.Mp4)
            throw new InvalidDataException("title-motion format must be mp4.");

        if ((link.Game, link.Source, link.Parameters.Selector) is not
            ((Game.Rol, MOVIE, FRAME) or (Game.Sc, CRYSTAL, CAMERA or FILES) or (Game.Fi, FIRE, CAMERA or FILES)))
            throw new InvalidDataException($"Unsupported title-motion source or selector for {link.Id}.");
    }

    public static void Validate(AssetLink link)
    {
        if (link.Format != AssetFormat.Png)
            throw new InvalidDataException("title-layer format must be png.");

        var time = link.Parameters.Milliseconds;
        var supported = (link.Game, link.Source, link.Parameters.Selector) switch
        {
            (Game.Rol, ATLASES, LYRIC_LOGO) => !time.HasValue,
            (Game.Rol, MOVIE, FRAME) or (Game.Sc, CRYSTAL, CAMERA or LOGO or FILES) or (Game.Fi, FIRE, CAMERA or LOGO or FILES) => time is >= FIRST_MILLISECOND,
            _ => false
        };
        if (!supported)
            throw new InvalidDataException($"Unsupported title-layer source, selector or milliseconds for {link.Id}.");
    }
}
