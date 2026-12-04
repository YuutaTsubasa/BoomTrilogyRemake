using Boom.Remake.Assets;

namespace Boom.Remake.Player;

public sealed class LevelMusic(Func<string, byte[]?> read, IReadOnlyDictionary<string, string> tracks) : IDisposable
{
    private const int SILENT = 0;
    private MediaVoice? _voice;
    private string? _event;
    public string? Playing { get; private set; }
    public int QueuedFrames => _voice?.QueuedFrames ?? SILENT;

    public void Update(string? musicEvent)
    {
        if (musicEvent == _event)
        {
            _voice?.Finished();
            return;
        }

        _event = musicEvent;
        _voice?.Dispose();
        _voice = null;
        Playing = null;
        if (musicEvent == null || !tracks.TryGetValue(musicEvent, out var id) || read(id) is not byte[] wave)
            return;

        _voice = new MediaVoice(PcmWaveReader.Read(wave), repeat: true);
        Playing = id;
    }

    public void Dispose()
    {
        _voice?.Dispose();
        _voice = null;
        Playing = null;
    }
}
