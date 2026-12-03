using Boom.Remake.Assets;
using SDL;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuAnimation : IDisposable
{
    private readonly PlayerTexture _still;
    private readonly Lazy<MenuMovie?> _movie;
    public PlayerTexture Texture => _movie.IsValueCreated && _movie.Value is {} movie ? movie.Texture : _still;

    public MenuAnimation(SDL_Renderer* renderer, byte[] still, LocalBundleReader bundle, string? movieId)
    {
        _still = new(renderer, still);
        _movie = new(() =>
        {
            if (movieId == null || !OperatingSystem.IsWindows() || !bundle.TryRead(movieId, out var bytes))
                return null;

            try { return new MenuMovie(renderer, bytes); }
            catch (Exception error) when (error is DllNotFoundException or SharpGen.Runtime.SharpGenException)
            {
                Console.Error.WriteLine($"Movie decoder unavailable for {movieId}: {error.Message}");
                return null;
            }
        });
    }

    public bool Advance(TimeSpan time) => _movie.Value?.Update(time) ?? false;
    public int Wait(TimeSpan time, int limit) => _movie.IsValueCreated ? _movie.Value?.Wait(time, limit) ?? limit : limit;

    public void Dispose()
    {
        if (_movie.IsValueCreated)
            _movie.Value?.Dispose();
        _still.Dispose();
    }
}
