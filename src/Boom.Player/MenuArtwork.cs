using Boom.Remake.Assets;
using SDL;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuArtwork : IDisposable
{
    private const string BACKGROUND = ".menu.background", LOGO = ".menu.logo";
    public PlayerTexture Background { get; }
    public PlayerTexture Logo { get; }
    public PlayerTexture Files { get; }

    private MenuArtwork(SDL_Renderer* renderer, byte[] background, byte[] logo, byte[] files)
    {
        Background = new(renderer, background);
        try
        {
            Logo = new(renderer, logo);
            Files = new(renderer, files);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public static MenuArtwork? Load(SDL_Renderer* renderer, LocalBundleReader bundle, MenuGame game) =>
        bundle.TryRead(game.Id + BACKGROUND, out var background) && bundle.TryRead(game.Id + LOGO, out var logo) && bundle.TryRead(game.FilesId, out var files)
            ? new(renderer, background, logo, files) : null;

    public void Dispose()
    {
        Files?.Dispose();
        Logo?.Dispose();
        Background.Dispose();
    }
}
