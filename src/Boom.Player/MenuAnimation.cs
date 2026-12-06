using Boom.Remake.Assets;
using SDL;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuAnimation : IDisposable
{
    private readonly PlayerTexture _still;
    private Func<TitleMovie?>? _open;
    private TitleMovie? _movie;
    public PlayerTexture Texture => _movie?.Texture ?? _still;

    public MenuAnimation(SDL_Renderer* renderer, byte[] still, LocalBundleReader bundle, string? movieId)
    {
        _still = new(renderer, still);
        if (movieId != null && (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()))
            _open = () =>
            {
                var file = LocalMovieFile.TryOpen(bundle, movieId);
                if (file == null)
                    return null;

                return OperatingSystem.IsWindows() ? new MenuMovie(renderer, file) : new PortableTitleMovie(renderer, file);
            };
    }

    public bool Advance(TimeSpan time)
    {
        try
        {
            if (_open != null)
            {
                var open = _open;
                _open = null;
                _movie = open();
            }

            return _movie?.Update(time) ?? false;
        }
        catch (Exception error) when (error is DllNotFoundException or IOException or InvalidDataException or SharpGen.Runtime.SharpGenException)
        {
            Console.Error.WriteLine($"Menu movie unavailable: {error.Message}");
            _movie?.Dispose();
            _movie = null;
            return true;
        }
    }

    public int Wait(TimeSpan time, int limit) => _movie?.Wait(time, limit) ?? limit;

    public void Dispose()
    {
        _movie?.Dispose();
        _still.Dispose();
    }
}
