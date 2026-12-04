using Boom.Remake.Assets;
using SDL;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuArtwork : IDisposable
{
    private const string BACKGROUND = ".menu.background", LOGO = ".menu.logo", MOTION = ".menu.motion";
    private readonly PlayerTexture _still;
    private MenuMovie? _movie;
    public PlayerTexture Background => _movie?.Texture ?? _still;
    public bool Animated => _movie != null;
    public PlayerTexture Logo { get; }
    public PlayerTexture Files { get; }

    private MenuArtwork(SDL_Renderer* renderer, byte[] background, byte[] logo, byte[] files, byte[]? movie)
    {
        _still = new(renderer, background);
        try
        {
            Logo = new(renderer, logo);
            Files = new(renderer, files);
            if (movie != null)
            {
                try { _movie = new(renderer, movie); }
                catch (Exception error) when (error is DllNotFoundException or InvalidDataException or SharpGen.Runtime.SharpGenException)
                {
                    Console.Error.WriteLine($"Title movie decoder unavailable: {error.Message}");
                }
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public static MenuArtwork? Load(SDL_Renderer* renderer, LocalBundleReader bundle, MenuGame game) =>
        bundle.TryRead(game.Id + BACKGROUND, out var background) && bundle.TryRead(game.Id + LOGO, out var logo) && bundle.TryRead(game.FilesId, out var files)
            ? new(renderer, background, logo, files, OperatingSystem.IsWindows() && bundle.TryRead(game.Id + MOTION, out var movie) ? movie : null) : null;

    public bool Advance(TimeSpan clock)
    {
        try { return _movie?.Update(clock) ?? false; }
        catch (Exception error) when (error is InvalidDataException or SharpGen.Runtime.SharpGenException)
        {
            Console.Error.WriteLine($"Title movie frame unavailable: {error.Message}");
            _movie?.Dispose();
            _movie = null;
            return true;
        }
    }

    public void Dispose()
    {
        Files?.Dispose();
        _movie?.Dispose();
        Logo?.Dispose();
        _still.Dispose();
    }
}
