using System.Diagnostics.CodeAnalysis;
using Boom.Remake.Display;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;

namespace Boom.Display.Checks;

[TestClass]
public sealed unsafe class PlayWindowChecks
{
    private const int START_WIDTH = 320, START_HEIGHT = 180, WIDTH = 640, HEIGHT = 360;

    private const string DUMMY = "dummy", LIBRARY = "Library", OPENING = "Opening", STAGE = "Stage";

    [TestMethod]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP016", Justification = "The check disposes early on purpose to test what happens after Dispose.")]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP017", Justification = "The check disposes early on purpose to test what happens after Dispose.")]
    public void CloseRequestMatchesOnlyItsLiveWindow()
    {
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var active = new PlayWindow(LIBRARY, START_WIDTH, START_HEIGHT, SDL_WindowFlags.SDL_WINDOW_HIDDEN);
        using var other = new PlayWindow(OPENING, START_WIDTH, START_HEIGHT, SDL_WindowFlags.SDL_WINDOW_HIDDEN);
        var request = new SDL_Event
        {
            window = new() { type = SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED, windowID = SDL_GetWindowID(active.Handle) }
        };

        Assert.IsFalse(PlayWindow.Quit(request, null));
        Assert.IsFalse(PlayWindow.Quit(request, other));
        Assert.IsFalse(other.Closed);
        Assert.IsTrue(PlayWindow.Quit(request, active));
        Assert.IsTrue(active.Closed);
        active.Dispose();
        Assert.IsFalse(PlayWindow.Quit(request, active));
        Assert.IsTrue(PlayWindow.Quit(new() { type = (uint)SDL_EventType.SDL_EVENT_QUIT }, null));
    }

    [TestMethod]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP016", Justification = "The check disposes early on purpose to test what happens after Dispose.")]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP017", Justification = "The check disposes early on purpose to test what happens after Dispose.")]
    public void ScreensReuseTheResizedWindowAndReleaseTheirRenderer()
    {
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var window = PlayWindow.Resizable(LIBRARY, START_WIDTH, START_HEIGHT);
        Assert.AreEqual(DUMMY, SDL_GetCurrentVideoDriver());
        var id = SDL_GetWindowID(window.Handle);
        Assert.IsTrue(SDL_SetWindowSize(window.Handle, WIDTH, HEIGHT));
        Assert.IsTrue(SDL_SyncWindow(window.Handle));

        Present(LIBRARY);
        Assert.ThrowsExactly<OperationCanceledException>(() =>
            window.Render(OPENING, (_, _) =>
            {
                new CancellationToken(true).ThrowIfCancellationRequested();
                return true;
            }));
        Present(STAGE);
        Present(LIBRARY);

        Assert.IsFalse(PlayWindow.Quit(default, window));
        Assert.IsFalse(window.Closed);
        Assert.IsTrue(PlayWindow.Quit(new() { type = (uint)SDL_EventType.SDL_EVENT_QUIT }, window));
        Assert.IsTrue(window.Closed);
        window.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => Present(LIBRARY));

        void Present(string title)
        {
            var presented = window.Render(title, (handle, renderer) =>
            {
                Assert.AreEqual(id, SDL_GetWindowID(handle));
                Assert.AreEqual(title, SDL_GetWindowTitle(handle));
                int width, height;
                Assert.IsTrue(SDL_GetWindowSize(handle, &width, &height));
                Assert.AreEqual(WIDTH, width);
                Assert.AreEqual(HEIGHT, height);
                return SDL_RenderClear(renderer) && SDL_RenderPresent(renderer);
            });
            Assert.IsTrue(presented);
            Assert.IsTrue(SDL_GetRenderer(window.Handle) == null);
        }
    }
}
