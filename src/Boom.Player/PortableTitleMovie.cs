using Boom.Remake.Assets;
using SDL;

namespace Boom.Remake.Player;

internal sealed unsafe class PortableTitleMovie : TitleMovie
{
    private const int FIRST = 0, NEXT = 1, UNREAD = -1, SEQUENTIAL_LIMIT = 12;
    private const double HALF = .5;
    private readonly int _count;
    private readonly LocalMovieFile _file;
    private IMovieSource _pipe = null!;
    private YuvMovieFrames _frames = null!;
    private int _index = UNREAD;
    public PlayerTexture Texture { get; }

    public PortableTitleMovie(SDL_Renderer* renderer, LocalMovieFile file)
    {
        _file = file;
        try
        {
            using var input = File.OpenRead(file.FilePath);
            _count = new MovieTracks(input).VideoSampleCount();
            _Open(TimeSpan.Zero);
            Texture = new(renderer, _frames);
        }
        catch { Dispose(); throw; }
    }

    public bool Update(TimeSpan clock)
    {
        var target = (int)(Math.Floor(clock.TotalSeconds / _frames.Seconds) % _count);
        if (target == _index)
            return false;

        if (target < _index || target - _index > SEQUENTIAL_LIMIT)
        {
            var seek = Math.Max(FIRST, target - HALF) * _frames.Seconds;
            _Open(TimeSpan.FromSeconds(seek));
            _index = target - NEXT;
        }

        if (!Enumerable.Range(FIRST, target - _index).All(_ => _frames.Next()))
        {
            _pipe.Finish();
            throw new InvalidDataException("The title clip ended before its declared frame count.");
        }

        _index = target;
        YuvTexture.Update(Texture.Handle, _frames);
        return true;
    }

    public int Wait(TimeSpan clock, int limit)
    {
        var remaining = _frames.Seconds - clock.TotalSeconds % _frames.Seconds;
        return (int)Math.Clamp(Math.Ceiling(TimeSpan.FromSeconds(remaining).TotalMilliseconds), NEXT, limit);
    }

    private void _Open(TimeSpan seek)
    {
        _pipe?.Dispose();
        _pipe = _file.Video(seek);
        _frames = new(_pipe.Output);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP007", Justification = "MenuAnimation hands over the LocalMovieFile it opened; after that this movie is its only owner.")]
    public void Dispose()
    {
        Texture?.Dispose();
        try { _pipe?.Dispose(); }
        finally { _file.Dispose(); }
    }
}
