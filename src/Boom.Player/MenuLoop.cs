using System.Diagnostics;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuLoop : IDisposable
{
    private const int FIRST = 0, MOVING_MS = 15, IDLE_MS = 65;
    private const float EASE = 12, SNAP = .35f, FULL = 1;
    private const string MUSIC = ".music.title", EVENT = ".event";
    private readonly PlayWindow _window;
    private readonly MenuScene _scene;
    private readonly MenuGamepads _pads;
    private readonly LocalBundleReader _bundle;
    private readonly float[] _widths;
    private readonly Stopwatch _movieClock = Stopwatch.StartNew(), _clock = Stopwatch.StartNew();
    private MediaVoice? _music;
    private bool _redraw = true;

    public TrilogyMenu Menu { get; private set; }

    public MenuLoop(PlayWindow window, MenuScene scene, MenuGamepads pads, LocalBundleReader bundle, TrilogyMenu menu)
    {
        _window = window;
        _scene = scene;
        _pads = pads;
        _bundle = bundle;
        Menu = menu;
        _widths = Enumerable.Range(FIRST, TrilogyMenu.GAMES).Select(_Target).ToArray();
        _SetMusic();
    }

    public bool Tick()
    {
        var moving = _Ease();
        var frameChanged = _scene.Advance(Menu, _widths, _movieClock.Elapsed);
        if (_redraw || frameChanged)
        {
            _scene.Draw(Menu, _widths);
            _redraw = false;
        }

        _music?.Finished();
        SDL_Event evt = default;
        var received = SDL_WaitEventTimeout(&evt, _scene.Wait(Menu, _widths, _movieClock.Elapsed, moving ? MOVING_MS : IDLE_MS));
        if (received && (SDL_EventType)evt.type is SDL_EventType.SDL_EVENT_WINDOW_EXPOSED or SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED)
            _redraw = true;
        var input = (received ? _pads.Read(evt) ?? BundledTrilogyMenu.Input(evt, _window) : null) ?? _pads.Repeat();
        _SyncControls();
        return input is {} value && _Apply(value);
    }

    public void Dispose() => _music?.Dispose();

    private void _SyncControls()
    {
        if (_scene.Controls == _pads.Controls)
            return;

        _scene.Controls = _pads.Controls;
        _redraw = true;
    }

    private bool _Apply(MenuInput input)
    {
        var previous = Menu;
        Menu = _scene.Apply(Menu, input);
        if (Menu.Page is MenuPage.Closed or MenuPage.Play)
            return true;

        _redraw = true;
        if (Menu.Game != previous.Game)
            _SetMusic();
        return false;
    }

    private bool _Ease()
    {
        var blend = FULL - MathF.Exp(-EASE * (float)_clock.Elapsed.TotalSeconds);
        _clock.Restart();
        return Enumerable.Range(FIRST, _widths.Length).Aggregate(false, (moving, i) => _EasePanel(i, blend) || moving);
    }

    private bool _EasePanel(int i, float blend)
    {
        var target = _Target(i);
        if (_widths[i] == target)
            return false;

        _widths[i] = float.Lerp(_widths[i], target, blend);
        if (Math.Abs(_widths[i] - target) < SNAP)
            _widths[i] = target;
        _redraw = true;
        return _widths[i] != target;
    }

    private float _Target(int i) => MenuPainter.WIDTH * Menu.PanelShare(i);

    private void _SetMusic()
    {
        _music?.Dispose();
        _music = null;
        if (!_scene.Available(Menu.Game))
            return;

        var title = MenuGame.ALL[Menu.Game].Id + MUSIC;
        if (_bundle.TryReadSoundEvent(title + EVENT, out var sound))
            _music = MediaVoice.OpenOptional(sound.Wave, sound.Event.Mode);
        else if (_bundle.TryRead(title, out var bytes))
            _music = MediaVoice.OpenOptional(PcmWaveReader.Read(bytes), PcmEventMode.Repeat);
    }
}
