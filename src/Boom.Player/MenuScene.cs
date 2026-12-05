using Boom.Remake.Assets;
using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuScene : IDisposable
{
    private const int FIRST = 0;
    private static readonly int[] GAMES = Enumerable.Range(FIRST, TrilogyMenu.GAMES).ToArray();
    private readonly SDL_Renderer* _renderer;
    private readonly MenuFont _font;
    private readonly MenuArtwork?[] _art = new MenuArtwork?[TrilogyMenu.GAMES];
    private readonly MenuSaveSlots _saves;
    public MenuControls Controls { get; set; } = MenuControls.KEYBOARD;

    public MenuScene(SDL_Renderer* renderer, LocalBundleReader bundle, string directory)
    {
        if (!SDL_SetRenderLogicalPresentation(renderer, MenuPainter.WIDTH, MenuPainter.HEIGHT, SDL_RendererLogicalPresentation.SDL_LOGICAL_PRESENTATION_LETTERBOX))
            throw new IOException(SDL_GetError());

        _renderer = renderer;
        var progress = new BundledSaveProgress(bundle);
        _saves = new(directory, MenuGame.ALL.Select(game => game.SaveKey), progress.Read);
        _font = new(renderer, bundle);
        try
        {
            Array.ForEach(GAMES, i =>
                _art[i] = MenuArtwork.Load(renderer, bundle, MenuGame.ALL[i]));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public bool Available(int game) => _art[game] != null;

    public TrilogyMenu Apply(TrilogyMenu menu, MenuInput input) => _saves.Apply(menu, input, Available(menu.Game));

    private IEnumerable<MenuAnimation> _Visible(TrilogyMenu menu, float[] widths)
    {
        if (menu.Page == MenuPage.Slots && !MenuGame.ALL[menu.Game].HasCardAtlas && _art[menu.Game] is {} current)
            return [current.Files];

        return GAMES.Where(i => widths[i] > FIRST && _art[i] != null).Select(i => _art[i]!.Background);
    }

    public bool Advance(TrilogyMenu menu, float[] widths, TimeSpan time) =>
        _Visible(menu, widths).Aggregate(false, (changed, layer) => layer.Advance(time) || changed);

    public int Wait(TrilogyMenu menu, float[] widths, TimeSpan time, int limit) =>
        _Visible(menu, widths).Aggregate(limit, (wait, layer) => layer.Wait(time, wait));

    public void Draw(TrilogyMenu menu, float[] widths, string? snapshot = null)
    {
        MenuPainter.Draw(_renderer, menu, _art, _font, widths, _saves, Controls);
        FileDialog.Draw(_renderer, _font, menu, _saves.Message);
        if (snapshot != null)
            PlayerTexture.Snapshot(_renderer, snapshot);
        if (!SDL_RenderPresent(_renderer))
            throw new IOException(SDL_GetError());
    }

    public void Dispose()
    {
        Array.ForEach(_art, game => game?.Dispose());
        _font.Dispose();
    }
}
