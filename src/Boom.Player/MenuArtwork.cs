using Boom.Remake.Assets;
using SDL;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuArtwork : IDisposable
{
    private const string BACKGROUND = ".menu.background", LOGO = ".menu.logo", MOTION = ".menu.motion";
    private const string FILE_MOTION = ".menu.files-motion";
    public MenuAnimation Background { get; }
    public PlayerTexture Logo { get; }
    public MenuAnimation Files { get; }

    private MenuArtwork(SDL_Renderer* renderer, LocalBundleReader bundle, MenuGame game, byte[] background, byte[] logo, byte[] files)
    {
        Background = new(renderer, background, bundle, game.Id + MOTION);
        try
        {
            Logo = new(renderer, logo);
            Files = new(renderer, files, bundle, game.HasCardAtlas ? null : game.Id + FILE_MOTION);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public static MenuArtwork? Load(SDL_Renderer* renderer, LocalBundleReader bundle, MenuGame game) =>
        bundle.TryRead(game.Id + BACKGROUND, out var background) && bundle.TryRead(game.Id + LOGO, out var logo) && bundle.TryRead(game.FilesId, out var files)
            ? new(renderer, bundle, game, background, logo, files) : null;

    public void Dispose()
    {
        Files?.Dispose();
        Logo?.Dispose();
        Background.Dispose();
    }
}
