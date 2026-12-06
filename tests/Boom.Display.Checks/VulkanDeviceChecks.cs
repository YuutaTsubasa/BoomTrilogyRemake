using System.Diagnostics.CodeAnalysis;
using Boom.Remake.Display;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;

namespace Boom.Display.Checks;

[TestClass]
public sealed unsafe class VulkanDeviceChecks
{
    [TestMethod]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP016", Justification = "The check disposes early on purpose to test what happens after Dispose.")]
    public void BorrowedWindowSurvivesAFrameFailureAndDeviceDisposal()
    {
        const string VIDEO = "BOOM_VULKAN_TEST_VIDEO", TITLE = "Vulkan handoff";
        const string NO_DISPLAY = "Set BOOM_VULKAN_TEST_VIDEO to the SDL video driver for an isolated Vulkan display.";
        const int INITIAL_WIDTH = 320, INITIAL_HEIGHT = 180, WIDTH = 512, HEIGHT = 288;
        var driver = Environment.GetEnvironmentVariable(VIDEO);
        if (string.IsNullOrEmpty(driver))
            Assert.Inconclusive(NO_DISPLAY);

        var previous = SDL_GetHint(SDL_HINT_VIDEO_DRIVER);
        var priority = SDL_HintPriority.SDL_HINT_OVERRIDE;
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, driver, priority));
        try
        {
            using var window = PlayWindow.Resizable(TITLE, INITIAL_WIDTH, INITIAL_HEIGHT);
            var id = SDL_GetWindowID(window.Handle);
            Assert.IsTrue(SDL_SetWindowSize(window.Handle, WIDTH, HEIGHT));
            Assert.IsTrue(SDL_SyncWindow(window.Handle));
            int pixelsWide, pixelsHigh;
            Assert.IsTrue(SDL_GetWindowSizeInPixels(window.Handle, &pixelsWide, &pixelsHigh));
            var expected = ((uint)pixelsWide, (uint)pixelsHigh);

            using var headless = new VulkanDevice(null);
            Assert.IsFalse(headless.HasWindow);
            Assert.ThrowsExactly<InvalidOperationException>(() => headless.Present((_, _, _, _) => Assert.Fail()));

            using (var gpu = new VulkanDevice(window.Handle))
            {
                Assert.IsTrue(gpu.HasWindow);
                Assert.ThrowsExactly<OperationCanceledException>(() => gpu.Present((_, _, _, _) => new CancellationToken(true).ThrowIfCancellationRequested()));
                var drew = false;
                gpu.Present((commands, target, width, height) =>
                {
                    Assert.IsTrue(commands != null && target != null);
                    Assert.AreEqual(expected, (width, height));
                    static void CheckPass(SDL_GPURenderPass* pass) => Assert.IsTrue(pass != null);
                    gpu.RenderDepth(commands, target, width, height, default, CheckPass);
                    drew = true;
                });
                Assert.IsTrue(drew);
                gpu.Dispose();
                Assert.ThrowsExactly<ObjectDisposedException>(() => gpu.Present((_, _, _, _) => Assert.Fail()));
            }

            Assert.IsTrue(window.Render(TITLE, (handle, renderer) =>
                SDL_GetWindowID(handle) == id && SDL_RenderClear(renderer) && SDL_RenderPresent(renderer)));
        }
        finally
        {
            if (previous == null)
                SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
            else
                SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, previous, priority);
        }
    }
}
