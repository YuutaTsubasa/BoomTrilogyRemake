using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;

namespace Boom.Remake.Player;

internal static class MenuCommands
{
    private const string MENU = BundledAssets.MENU, PREVIEW = "menu-preview", TITLE = "Sonic Boom";
    private const string PLANAR_STAGE = "--planar-stage", PLANAR_STAGE_ASSET = "--planar-stage-asset";
    internal const string CRYSTAL_START_STAGE = "play.crystal.start";
    internal const string BEACH_STAGE = "sc.level.beach";
    private const int FIRST_SLOT = 1, FIRST_GAME = 0;

    public static bool Run(string[] args, int width, int height) => args switch
    {
        [PREVIEW, var path, var code, var page, var number, var png, .. var optional] when optional is [] or [_] or [_, _] =>
            _Preview(path, code, page, number, png, optional, width, height),
        [MENU, var path, var saves, PLANAR_STAGE, var stage] => _Menu(path, [saves], width, height, _LoadStage(stage)),
        [MENU, var path, var saves, PLANAR_STAGE_ASSET, var id] => _Menu(path, [saves], width, height, stageAsset: id),
        [MENU, var path, .. var rest] when rest is [] or [_] => _Menu(path, rest, width, height),
        _ => OpeningCommands.Run(args, TITLE, width, height)
    };

    public const string USAGE =
        "menu [<bundle> [save directory [--planar-stage <stage.json> | --planar-stage-asset <asset ID>]]] | menu-preview <bundle> <rol|sc|fi> <library|title|slots> <slot 1-3> <output.png> [save directory [milliseconds]]";

    private static bool _Menu(string path, string[] rest, int width, int height, PlanarStageDefinition? stage = null, string? stageAsset = null)
    {
        using var library = new LocalBundleReader(path);
        if (stageAsset is not null)
            stage = LoadBundledStage(library, stageAsset);

        using var window = new PlayWindow(TITLE, width, height);
        var directory = _SaveDirectory(rest);
        MenuPlayFlow.Run(initial => BundledTrilogyMenu.Run(window, library, directory, initial),
            state => PlaySelection(window, library, directory, state, stage));
        return true;
    }

    internal static MenuPlayEnd PlaySelection(PlayWindow window, LocalBundleReader library, string directory, TrilogyMenu state, PlanarStageDefinition? stage)
    {
        var selected = MenuGame.ALL[state.Game];
        var slot = new SaveSlotFiles(directory, selected.SaveKey, state.Slot);
        if (!slot.Occupied && BundledOpeningMovie.Play(window, library, selected.Id) is {} opening)
        {
            OpeningCommands.Report(selected.Id, opening);
            if (opening.End == PlaybackEnd.Closed)
                return MenuPlayEnd.Leave;
        }

        Console.WriteLine($"Selected {selected.Name}, file {state.Slot + FIRST_SLOT}.");
        if (selected.Id != MenuGame.CRYSTAL)
            return MenuPlayEnd.Leave;

        return (stage ?? _BundledStartStage(library)) is {} supplied
            ? _PlayPlanar(window, library, supplied, slot) : MenuPlayEnd.Leave;
    }

    private static PlanarStageDefinition? _BundledStartStage(LocalBundleReader library) =>
        library.TryRead(CRYSTAL_START_STAGE, out var bytes) || library.TryRead(BEACH_STAGE, out bytes) ? _ReadStage(bytes) : null;

    private static MenuPlayEnd _PlayPlanar(PlayWindow window, LocalBundleReader library, PlanarStageDefinition stage, SaveSlotFiles slot) =>
        stage.SceneAsset is {} asset ? PlanarSceneWindow.Play(window, stage, slot, StaticGlbScene.Read(asset, library.Read(asset)), library)
            : PlanarStageView.Play(window, stage, slot, library);

    private static PlanarStageDefinition _LoadStage(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidDataException("Expected a path to the planar stage definition.");

        using var input = File.OpenRead(path);
        return PlanarStageDefinition.Read(input);
    }

    internal static PlanarStageDefinition LoadBundledStage(LocalBundleReader library, string id) => _ReadStage(library.Read(id));

    private static PlanarStageDefinition _ReadStage(byte[] bytes)
    {
        using var input = new MemoryStream(bytes, writable: false);
        return PlanarStageDefinition.Read(input);
    }

    private static bool _Preview(string path, string code, string pageName, string number, string png, string[] optional, int width, int height)
    {
        var game = Array.FindIndex(MenuGame.ALL, item => item.Id == code);
        if (game < FIRST_GAME || !Enum.TryParse<MenuPage>(pageName, ignoreCase: true, out var page) || page is not (MenuPage.Library or MenuPage.Title or MenuPage.Slots)
            || !int.TryParse(number, out var slot) || slot is < FIRST_SLOT or > TrilogyMenu.FILES)
            throw new InvalidDataException("Expected rol, sc or fi; library, title or slots; and a slot from 1 to 3.");

        var selected = new int[TrilogyMenu.GAMES];
        selected[game] = slot - FIRST_SLOT;
        using var library = new LocalBundleReader(path);
        using var preview = new PlayWindow(TITLE, width, height, SDL.SDL_WindowFlags.SDL_WINDOW_HIDDEN);
        BundledTrilogyMenu.Preview(preview, library, _SaveDirectory(optional), new(game, selected, page), png, _Time(optional));
        return true;
    }

    private static TimeSpan _Time(string[] optional)
    {
        if (optional is not [_, var timestamp])
            return TimeSpan.Zero;

        if (!int.TryParse(timestamp, out var milliseconds) || milliseconds < FIRST_GAME)
            throw new InvalidDataException("Expected a nonnegative preview time in milliseconds.");

        return TimeSpan.FromMilliseconds(milliseconds);
    }

    private static string _SaveDirectory(string[] optional) =>
        optional.FirstOrDefault() ?? TrilogySaveDirectory.Open(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
}
