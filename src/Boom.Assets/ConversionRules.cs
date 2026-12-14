namespace Boom.Remake.Assets;

internal static class ConversionRules
{
    private const int MIN_SCALE = 1, MAX_SCALE = 4, MIN_KBPS = 64, MAX_KBPS = 320;
    private const string WII_STREAM = ".wiiu.stream", HANDHELD_ARCHIVE = ".asan.cooked", LEVEL_PACKAGE = "/All_Combined.asan.cooked";
    private const string TOMB = "/content/Sonic_Crytek/Levels/level01_lyricstomb.wiiu.stream";
    private const string CHARACTERS = "objects/characters/", CHARACTER_EXTENSION = ".chr";
    private const string WII_LEVELS = "/content/Sonic_Crytek/Levels/", HANDHELD_LEVELS = "/Levels/";
    private const string LEVEL_INDEX = "/Scripts/LevelList.xmb";
    private const string BEACH = "/Levels/Coast/Beach01/All_Combined.asan.cooked";
    private const string ENGLISH_TEXT = "/content/Sonic_Crytek/english_xml.wiiu.stream";
    private const string GLOBAL_ARCHIVE = "/content/Sonic_Crytek/global.wiiu.stream";
    private const string LEVEL_RECORDS = "/Scripts/LevelRecords.xmb";
    private const string IGC = "/Levels/IGCCharacters/", SCRIPT_ROOT = "/Scripts/", DIRECTOR = "/Director.xmb";
    private const string SONIC = "Sonic", TAILS = "Tails", KNUCKLES = "Knuckles", STICKS = "Sticks";
    private const char SLASH = '/', UNDERSCORE = '_';
    private const string SC_MAP = "/Scripts/Levels/Frontend/Map/LevelParams.xmb", FI_MAP = "/Scripts/Levels/WorldMap/Frontend/LevelParams.xmb";
    private static readonly Dictionary<(AssetKind Kind, Game Game), string> CAMPAIGN_SOURCES = new()
    {
        [(AssetKind.LevelIndex, Game.Sc)] = LEVEL_INDEX,
        [(AssetKind.LevelIndex, Game.Fi)] = LEVEL_INDEX,
        [(AssetKind.TreasureIndex, Game.Sc)] = LEVEL_INDEX,
        [(AssetKind.TreasureIndex, Game.Fi)] = LEVEL_INDEX,
        [(AssetKind.LevelTargets, Game.Fi)] = LEVEL_RECORDS,
        [(AssetKind.CampaignMap, Game.Sc)] = SC_MAP,
        [(AssetKind.CampaignMap, Game.Fi)] = FI_MAP
    };
    private const string DDS = ".dds", TGA = ".tga", XML = ".xml";
    private const string BMP = ".bmp", PNG = ".png", JPG = ".jpg";
    private const string FSB = ".fsb", AWB = ".awb", ACB = ".acb", FEV = ".fev";
    private static readonly string[] IMAGE_SOURCES = [TGA, BMP, PNG, JPG];
    private static readonly string[] SAMPLE_SOURCES = [FSB, AWB, ACB, FEV];
    private const StringComparison EXTENSION_CASE = StringComparison.OrdinalIgnoreCase;

    public static void Validate(AssetLink link)
    {
        var options = link.Parameters;
        _ValidateHiddenTranslucentVolumes(link);
        if (link.Kind != AssetKind.SoundEvent && options.WaveId != null)
            throw new InvalidDataException("waveId is only supported by sound-event.");

        if (link.Kind != AssetKind.TitleLayer && options.Milliseconds.HasValue)
            throw new InvalidDataException("milliseconds is only supported by title-layer.");

        if (link.Kind != AssetKind.Image && (options.Scale != null || options.Filter != null))
            throw new InvalidDataException("scale and filter are only supported for image.");

        if (link.Kind != AssetKind.Sample && options.Kbps != null)
            throw new InvalidDataException("kbps is only supported for MP3 samples.");

        if (link.Kind is not (AssetKind.Particle or AssetKind.AtlasLayout) && options.Entry != null)
            throw new InvalidDataException("entry is only supported for particle and atlas-layout.");

        switch (link.Kind)
        {
            case AssetKind.Image: _Image(link); break;
            case AssetKind.Sample: _Sample(link); break;
            case AssetKind.SoundEvent: PcmEvent.CheckRecipe(link); break;
            case AssetKind.Texture: _Texture(link); break;
            case AssetKind.TitleLayer: TitleLayer.Validate(link); break;
            case AssetKind.MovieCaptions: MovieCaptionRecipe.Validate(link); break;
            case AssetKind.Movie: _Movie(link); break;
            case AssetKind.LocationNames:
            case AssetKind.TextTable:
            case AssetKind.ObjectiveIndex: _CampaignText(link); break;
            case AssetKind.TitleMotion: TitleLayer.ValidateMotion(link); break;
            case AssetKind.AtlasLayout: _AtlasLayout(link); break;
            case AssetKind.Camera: _Camera(link); break;
            case AssetKind.Particle: _Particle(link); break;
            case AssetKind.OpeningStage: _OpeningStage(link); break;
            case AssetKind.LevelStage: _LevelStage(link); break;
            case AssetKind.Character: _Character(link); break;
            case AssetKind.Hero: _Model(link, named: true); break;
            case AssetKind.Scene: _Model(link, named: false); break;
            case AssetKind.LevelIndex:
            case AssetKind.TreasureIndex:
            case AssetKind.LevelTargets:
            case AssetKind.CampaignMap: _Campaign(link); break;
            case AssetKind.IgcActor: _IgcActor(link); break;
            case AssetKind.ParticleTimeline: _ParticleTimeline(link); break;
            case AssetKind.AdventurePerformance: _AdventurePerformer(link); break;
            default: throw new InvalidDataException($"Unsupported asset kind: {link.Kind}.");
        }
    }

    private static void _ValidateHiddenTranslucentVolumes(AssetLink link)
    {
        if (link.Parameters.HiddenTranslucentVolumes is not { } names)
            return;

        if (link.Kind != AssetKind.Scene || link.Game == Game.Rol)
            throw new InvalidDataException("hiddenTranslucentVolumes is only supported by 3DS scene recipes.");

        if (!names.All(HandheldMaterialHeader.IsValidName) || names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length)
            throw new InvalidDataException("hiddenTranslucentVolumes must contain unique material names from the 3DS material header.");
    }

    private static void _CampaignText(AssetLink link)
    {
        var source = link.Kind is AssetKind.LocationNames or AssetKind.TextTable ? ENGLISH_TEXT : GLOBAL_ARCHIVE;
        if (link.Game != Game.Rol || link.Format != AssetFormat.Json || link.Source != source || link.Parameters != new ImportOptions())
            throw new InvalidDataException("Expected the original Wii U campaign metadata archive without parameters.");
    }

    private static void _Movie(AssetLink link)
    {
        const string SC = "/Movies/MOV_Intro.moflex", FI = "/Movies/MOV01_FireIceIntro.moflex";
        if (!MovieCaptionRecipe.IsWiiMovie(link) && (link.Game, link.Source) is not ((Game.Sc, SC) or (Game.Fi, FI)))
            throw new InvalidDataException("Expected the handheld opening movie or a Wii U Bink 2 disc movie.");

        _Format(link, AssetFormat.Mp4);
        _Selector(link, required: false);
    }

    private static void _AtlasLayout(AssetLink link)
    {
        if (link.Game == Game.Rol)
            throw new InvalidDataException("atlas-layout requires a 3DS game.");

        _Format(link, AssetFormat.Json);
        var selector = link.Parameters.Selector;
        if (string.IsNullOrEmpty(selector) || !selector.All(c => char.IsAsciiLetterOrDigit(c) || c == UNDERSCORE))
            throw new InvalidDataException("atlas-layout selector must name a scene root.");

        if (!link.Source.StartsWith(HANDHELD_LEVELS, StringComparison.Ordinal) || !link.Source.EndsWith(LEVEL_PACKAGE, StringComparison.Ordinal))
            throw new InvalidDataException("source must point to a handheld level archive.");

        if (link.Parameters.Entry is not string texture || !RecipePath.IsFileName(texture) || !texture.EndsWith(TGA, EXTENSION_CASE))
            throw new InvalidDataException("atlas-layout entry must be the atlas texture filename.");
    }

    private static void _IgcActor(AssetLink link)
    {
        if (link.Game == Game.Rol)
            throw new InvalidDataException("igc-actor requires a 3DS game.");

        _Format(link, AssetFormat.Glb);
        var selector = link.Parameters.Selector;
        if (string.IsNullOrEmpty(selector) || !selector.All(char.IsAsciiLetterOrDigit))
            throw new InvalidDataException("igc-actor selector must be an alphanumeric character name.");

        if (!link.Source.StartsWith(IGC, StringComparison.Ordinal) || !link.Source.EndsWith(LEVEL_PACKAGE, StringComparison.Ordinal)
            || link.Source.Length <= IGC.Length + LEVEL_PACKAGE.Length || link.Source[IGC.Length..^LEVEL_PACKAGE.Length].Contains(SLASH))
            throw new InvalidDataException("source must point to an IGC character archive.");
    }

    private static void _ParticleTimeline(AssetLink link)
    {
        if (link.Game == Game.Rol)
            throw new InvalidDataException("particle-timeline requires a 3DS game.");

        _Format(link, AssetFormat.Json);
        var selector = link.Parameters.Selector;
        if (string.IsNullOrEmpty(selector) || !selector.All(c => char.IsAsciiLetterOrDigit(c) || c == UNDERSCORE))
            throw new InvalidDataException("particle-timeline selector must be an event name.");

        if (!link.Source.StartsWith(SCRIPT_ROOT, StringComparison.Ordinal) || !link.Source.EndsWith(DIRECTOR, StringComparison.Ordinal))
            throw new InvalidDataException("source must point to a Director.xmb script.");
    }

    private static void _AdventurePerformer(AssetLink link)
    {
        if (link.Game != Game.Sc)
            throw new InvalidDataException($"{link.Kind} requires Shattered Crystal.");

        _Format(link, AssetFormat.Json);
        var selector = link.Parameters.Selector;
        if (selector is not (SONIC or TAILS or KNUCKLES or STICKS))
            throw new InvalidDataException("selector must name a Shattered Crystal playable character.");

        if (link.Source != IGC + selector + LEVEL_PACKAGE)
            throw new InvalidDataException($"source must point to the IGC archive for {selector}.");
    }

    private static void _Campaign(AssetLink link)
    {
        if (!CAMPAIGN_SOURCES.TryGetValue((link.Kind, link.Game), out var source))
            throw new InvalidDataException($"{link.Kind} requires a 3DS game.");

        _Format(link, AssetFormat.Json);
        _Selector(link, required: false);
        if (link.Source != source)
            throw new InvalidDataException($"source must be {source}.");
    }

    private static void _Image(AssetLink link)
    {
        _Format(link, AssetFormat.Png);
        _Selector(link, required: false);
        _SourceExtension(link, IMAGE_SOURCES);
        if (link.Parameters.Scale is < MIN_SCALE or > MAX_SCALE)
            throw new InvalidDataException($"scale must be between {MIN_SCALE} and {MAX_SCALE}.");

        if (link.Parameters.Filter.HasValue && !link.Parameters.Scale.HasValue)
            throw new InvalidDataException("filter requires scale.");
    }

    private static void _Sample(AssetLink link)
    {
        _Selector(link, required: true);
        _SourceExtension(link, SAMPLE_SOURCES);
        if (link.Format is not (AssetFormat.Wav or AssetFormat.Mp3))
            throw new InvalidDataException("sample format must be wav or mp3.");

        if (link.Format == AssetFormat.Wav && link.Parameters.Kbps.HasValue)
            throw new InvalidDataException("kbps requires mp3 format.");

        if (link.Parameters.Kbps is < MIN_KBPS or > MAX_KBPS)
            throw new InvalidDataException($"kbps must be between {MIN_KBPS} and {MAX_KBPS}.");
    }

    private static void _Texture(AssetLink link)
    {
        _Format(link, AssetFormat.Png);
        var wii = link.Game == Game.Rol;
        _SourceExtension(link, wii ? WII_STREAM : HANDHELD_ARCHIVE);
        var selector = link.Parameters.Selector;
        if (selector == null || !(wii ? RecipePath.IsEntry(selector) : RecipePath.IsFileName(selector)))
            throw new InvalidDataException("texture selector must be a relative archive entry on Wii U or a filename on 3DS.");

        var extension = wii ? DDS : TGA;
        if (!selector.EndsWith(extension, EXTENSION_CASE))
            throw new InvalidDataException($"texture selector must end with {extension}.");
    }

    private static void _Camera(AssetLink link)
    {
        if (link.Game == Game.Rol)
            throw new InvalidDataException("camera requires a 3DS game.");

        _Format(link, AssetFormat.Json);
        _Selector(link, required: true);
        _Level(link);
    }

    private static void _Particle(AssetLink link)
    {
        if (link.Game != Game.Rol)
            throw new InvalidDataException("particle requires Rise of Lyric.");

        _Format(link, AssetFormat.Xml);
        _Selector(link, required: true);
        _SourceExtension(link, WII_STREAM);
        if (link.Parameters.Entry is not string entry || !RecipePath.IsEntry(entry) || !entry.EndsWith(XML, EXTENSION_CASE))
            throw new InvalidDataException("particle entry must be a relative XML archive path.");
    }

    private static void _OpeningStage(AssetLink link)
    {
        _Format(link, AssetFormat.Json);
        _Selector(link, required: false);
        if (link.Game != Game.Rol || link.Source != TOMB)
            throw new InvalidDataException("Expected the Wii U opening tomb archive.");
    }

    private static void _LevelStage(AssetLink link)
    {
        if (link.Game != Game.Rol && !(link.Game == Game.Sc && link.Source == BEACH))
            throw new InvalidDataException("Expected a Wii U level archive or the Shattered Crystal Beach01 archive.");

        _Format(link, AssetFormat.Json);
        _Selector(link, required: false);
        _Level(link);
    }

    private static void _Character(AssetLink link)
    {
        _Model(link, named: true);
        var path = link.Parameters.Selector!;
        if (link.Game != Game.Rol || !RecipePath.IsEntry(path) || !path.StartsWith(CHARACTERS, StringComparison.OrdinalIgnoreCase)
            || !path.EndsWith(CHARACTER_EXTENSION, StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(Path.GetFileNameWithoutExtension(path)))
            throw new InvalidDataException("A character recipe must select a Wii U CHR under objects/characters/.");
    }

    private static void _Model(AssetLink link, bool named)
    {
        _Format(link, AssetFormat.Glb);
        _Selector(link, required: named);
        _Level(link);
    }

    private static void _Level(AssetLink link)
    {
        var root = link.Game == Game.Rol ? WII_LEVELS : HANDHELD_LEVELS;
        if (!link.Source.StartsWith(root, StringComparison.Ordinal))
            throw new InvalidDataException($"source must start with {root}");

        _SourceExtension(link, link.Game == Game.Rol ? WII_STREAM : LEVEL_PACKAGE);
    }

    private static void _SourceExtension(AssetLink link, params string[] suffixes)
    {
        if (!suffixes.Any(suffix => link.Source.EndsWith(suffix, EXTENSION_CASE)))
            throw new InvalidDataException($"source must end with {string.Join(" or ", suffixes)}.");
    }

    private static void _Format(AssetLink link, AssetFormat format)
    {
        if (link.Format != format)
            throw new InvalidDataException($"format must be {format.ToString().ToLowerInvariant()} for {link.Kind}.");
    }

    private static void _Selector(AssetLink link, bool required)
    {
        if (required && string.IsNullOrWhiteSpace(link.Parameters.Selector))
            throw new InvalidDataException($"selector must name a {link.Kind} entry.");

        if (!required && link.Parameters.Selector != null)
            throw new InvalidDataException($"selector is unused for {link.Kind}.");
    }
}
