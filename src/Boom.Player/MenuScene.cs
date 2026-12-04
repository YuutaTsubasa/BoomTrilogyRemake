using Boom.Remake.Assets;
using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuScene : IDisposable
{
    private const int FIRST = 0;
    private readonly SDL_Renderer* _renderer;
    private readonly MenuFont _font;
    private readonly MenuArtwork?[] _art = new MenuArtwork?[TrilogyMenu.GAMES];
    private readonly bool[][] _saves;

    public MenuScene(SDL_Renderer* renderer, LocalBundleReader bundle, string directory)
    {
        if (!SDL_SetRenderLogicalPresentation(renderer, MenuPainter.WIDTH, MenuPainter.HEIGHT, SDL_RendererLogicalPresentation.SDL_LOGICAL_PRESENTATION_LETTERBOX))
            throw new IOException(SDL_GetError());

        _renderer = renderer;
        _saves = Array.ConvertAll(MenuGame.ALL, game => Enumerable.Range(FIRST, TrilogyMenu.FILES)
            .Select(slot => File.Exists(Path.Combine(directory, game.SaveName(slot)))).ToArray());
        _font = new(renderer, bundle);
        try
        {
            Array.ForEach(Enumerable.Range(FIRST, TrilogyMenu.GAMES).ToArray(), i =>
                _art[i] = MenuArtwork.Load(renderer, bundle, MenuGame.ALL[i]));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public bool Available(int game) => _art[game] != null;

    public void Draw(TrilogyMenu menu, float[] widths, string? snapshot = null)
    {
        MenuPainter.Draw(_renderer, menu, _art, _font, widths, _saves);
        if (snapshot != null)
            _Snapshot(snapshot);
        if (!SDL_RenderPresent(_renderer))
            throw new IOException(SDL_GetError());
    }

    private void _Snapshot(string path)
    {
        const string PNG = ".png";
        if (!path.EndsWith(PNG, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Menu snapshots require a .png destination.");

        var destination = Path.GetFullPath(path);
        var temporary = Path.Combine(Path.GetDirectoryName(destination)!, Path.GetRandomFileName());
        var surface = SDL_RenderReadPixels(_renderer, null);
        if (surface == null)
            throw new IOException(SDL_GetError());

        try
        {
            if (!SDL_SavePNG(surface, temporary))
                throw new IOException(SDL_GetError());

            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            SDL_DestroySurface(surface);
            File.Delete(temporary);
        }
    }

    public void Dispose()
    {
        Array.ForEach(_art, game => game?.Dispose());
        _font.Dispose();
    }
}
