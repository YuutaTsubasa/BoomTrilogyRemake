using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Display;

public sealed unsafe partial class VulkanDevice : IDisposable
{
    public delegate void Draw(SDL_GPUCommandBuffer* commands, SDL_GPUTexture* target, uint width, uint height);
    public const SDL_GPUShaderFormat SHADER_FORMAT = SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_SPIRV;
    private const string DRIVER = "vulkan", ERROR_PREFIX = "SDL Vulkan: ";
    private const uint FRAMES_IN_FLIGHT = 2;
    private SDL_Window* _window;
    public SDL_GPUDevice* Handle { get; private set; }
    public bool HasWindow => _window != null;
    public SDL_GPUTextureFormat ColorFormat { get; }

    public VulkanDevice(SDL_Window* window)
    {
        Handle = SDL_CreateGPUDevice(SHADER_FORMAT, false, DRIVER);
        if (Handle == null)
            throw _Error();

        try
        {
            if (!string.Equals(SDL_GetGPUDeviceDriver(Handle), DRIVER, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("SDL did not select the requested Vulkan driver.");

            ColorFormat = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM;
            const SDL_GPUTextureFormat Z32 = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_D32_FLOAT;
            DepthFormat = SDL_GPUTextureSupportsFormat(Handle, Z32, SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D, DEPTH_TARGET)
                ? Z32 : SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_D16_UNORM;
            if (window == null)
                return;

            if (!SDL_ClaimWindowForGPUDevice(Handle, window))
                throw _Error();

            _window = window;
            ColorFormat = SDL_GetGPUSwapchainTextureFormat(Handle, window);
            if (!SDL_SetGPUAllowedFramesInFlight(Handle, FRAMES_IN_FLIGHT))
                throw _Error();
        }
        catch { Dispose(); throw; }
    }

    public void Present(Draw draw)
    {
        ObjectDisposedException.ThrowIf(Handle == null, this);
        ArgumentNullException.ThrowIfNull(draw);
        if (!HasWindow)
            throw new InvalidOperationException("Present requires a window.");

        var commands = SDL_AcquireGPUCommandBuffer(Handle);
        if (commands == null)
            throw _Error();

        SDL_GPUTexture* target;
        uint width, height;
        if (!SDL_WaitAndAcquireGPUSwapchainTexture(commands, _window, &target, &width, &height))
        {
            var error = _Error();
            SDL_CancelGPUCommandBuffer(commands);
            throw error;
        }

        try
        {
            if (target != null)
                draw(commands, target, width, height);
        }
        catch
        {
            SDL_SubmitGPUCommandBuffer(commands);
            throw;
        }

        if (!SDL_SubmitGPUCommandBuffer(commands))
            throw _Error();
    }

    public void Dispose()
    {
        if (Handle == null)
            return;

        if (_depth != null)
            SDL_ReleaseGPUTexture(Handle, _depth);
        _depth = null;
        if (_window != null)
            SDL_ReleaseWindowFromGPUDevice(Handle, _window);
        _window = null;
        SDL_DestroyGPUDevice(Handle);
        Handle = null;
    }

    private static IOException _Error() => new(ERROR_PREFIX + SDL_GetError());
}
