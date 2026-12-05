using Boom.Remake.Assets;

namespace Boom.Remake.Player;

public sealed class LevelMusic : IDisposable
{
    private const int SILENT = 0;
    private readonly Func<string, byte[]?> _read;
    private readonly IReadOnlyDictionary<string, string> _tracks;
    private readonly Func<PcmWave, MediaVoice> _open;
    private MediaVoice? _voice;
    private string? _event;
    public string? Playing { get; private set; }
    public string? DeviceError { get; private set; }
    public int QueuedFrames => (int)Math.Min(int.MaxValue, _voice?.QueuedFrames ?? SILENT);

    public LevelMusic(Func<string, byte[]?> read, IReadOnlyDictionary<string, string> tracks)
        : this(read, tracks, wave => new MediaVoice(wave, PcmEventMode.Repeat))
    {
    }

    internal LevelMusic(Func<string, byte[]?> read, IReadOnlyDictionary<string, string> tracks, Func<PcmWave, MediaVoice> open) =>
        (_read, _tracks, _open) = (read, tracks, open);

    public void Update(string? musicEvent)
    {
        if (musicEvent == _event)
        {
            _Device(() => _voice?.Finished());
            return;
        }

        _event = musicEvent;
        _Stop();
        if (musicEvent == null || !_tracks.TryGetValue(musicEvent, out var id) || _read(id) is not byte[] data)
            return;

        var wave = PcmWaveReader.Read(data);
        _Device(() =>
        {
            _voice = _open(wave);
            Playing = id;
        });
    }

    private void _Device(Action play)
    {
        try
        {
            play();
        }
        catch (IOException error)
        {
            _Stop();
            DeviceError = error.Message;
        }
    }

    private void _Stop()
    {
        _voice?.Dispose();
        _voice = null;
        Playing = null;
    }

    public void Dispose() => _Stop();
}
