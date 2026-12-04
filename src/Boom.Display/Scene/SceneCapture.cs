using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Display.Scene;

public static unsafe class SceneCapture
{
    public delegate void Draw(SDL_GPUCommandBuffer* commands, SDL_GPUTexture* target, uint width, uint height);
    private const uint ONE = 1, RGBA = 4;
    private const nint NO_DATA = 0;

    public static byte[] Rgba(VulkanDevice gpu, uint width, uint height, Draw draw)
    {
        if (gpu.ColorFormat != SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM)
            throw new InvalidOperationException("Offscreen captures need an RGBA device.");

        var targetInfo = new SDL_GPUTextureCreateInfo { width = width, height = height, num_levels = ONE, layer_count_or_depth = ONE,
            format = gpu.ColorFormat, usage = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET };
        var target = SDL_CreateGPUTexture(gpu.Handle, &targetInfo);
        if (target == null)
            throw new IOException(SDL_GetError());

        try
        {
            var transferInfo = new SDL_GPUTransferBufferCreateInfo { size = checked(width * height * RGBA),
                usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD };
            var transfer = SDL_CreateGPUTransferBuffer(gpu.Handle, &transferInfo);
            if (transfer == null)
                throw new IOException(SDL_GetError());

            try
            {
                var commands = SDL_AcquireGPUCommandBuffer(gpu.Handle);
                if (commands == null)
                    throw new IOException(SDL_GetError());

                try
                {
                    draw(commands, target, width, height);
                    var copy = SDL_BeginGPUCopyPass(commands);
                    var source = new SDL_GPUTextureRegion { texture = target, w = width, h = height, d = ONE };
                    var destination = new SDL_GPUTextureTransferInfo { transfer_buffer = transfer };
                    SDL_DownloadFromGPUTexture(copy, &source, &destination);
                    SDL_EndGPUCopyPass(copy);
                }
                catch
                {
                    SDL_CancelGPUCommandBuffer(commands);
                    throw;
                }

                var fence = SDL_SubmitGPUCommandBufferAndAcquireFence(commands);
                if (fence == null)
                    throw new IOException(SDL_GetError());

                try
                {
                    if (!SDL_WaitForGPUFences(gpu.Handle, true, &fence, ONE))
                        throw new IOException(SDL_GetError());
                }
                finally { SDL_ReleaseGPUFence(gpu.Handle, fence); }

                var data = SDL_MapGPUTransferBuffer(gpu.Handle, transfer, false);
                if (data == NO_DATA)
                    throw new IOException(SDL_GetError());

                try { return new ReadOnlySpan<byte>((void*)data, checked((int)transferInfo.size)).ToArray(); }
                finally { SDL_UnmapGPUTransferBuffer(gpu.Handle, transfer); }
            }
            finally { SDL_ReleaseGPUTransferBuffer(gpu.Handle, transfer); }
        }
        finally { SDL_ReleaseGPUTexture(gpu.Handle, target); }
    }

    public static void SavePng(byte[] rgba, int width, int height, string path)
    {
        fixed (byte* pixels = rgba)
        {
            var surface = SDL_CreateSurfaceFrom(width, height, SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888, (nint)pixels, width * (int)RGBA);
            if (surface == null)
                throw new IOException(SDL_GetError());

            try
            {
                if (!SDL_SavePNG(surface, path))
                    throw new IOException(SDL_GetError());
            }
            finally { SDL_DestroySurface(surface); }
        }
    }
}
