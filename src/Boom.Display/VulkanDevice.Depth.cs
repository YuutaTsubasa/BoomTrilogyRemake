using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Display;

public sealed unsafe partial class VulkanDevice
{
    public delegate void DrawPass(SDL_GPURenderPass* pass);
    private const SDL_GPUTextureUsageFlags DEPTH_TARGET = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET;
    private const uint ONE_TARGET = 1;
    private SDL_GPUTexture* _depth;
    private (uint Width, uint Height) _depthSize;
    public SDL_GPUTextureFormat DepthFormat { get; }

    public static SDL_GPUDepthStencilState OpaqueDepth => new()
    {
        compare_op = SDL_GPUCompareOp.SDL_GPU_COMPAREOP_LESS, enable_depth_test = true, enable_depth_write = true
    };

    public void RenderDepth(SDL_GPUCommandBuffer* commands, SDL_GPUTexture* target, uint width, uint height,
        SDL_FColor clear, DrawPass draw)
    {
        ObjectDisposedException.ThrowIf(Handle == null, this);
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(draw);
        ArgumentOutOfRangeException.ThrowIfZero(width);
        ArgumentOutOfRangeException.ThrowIfZero(height);
        if (_depthSize != (width, height))
        {
            var info = new SDL_GPUTextureCreateInfo { width = width, height = height, layer_count_or_depth = ONE_TARGET,
                num_levels = ONE_TARGET, format = DepthFormat, usage = DEPTH_TARGET };
            var replacement = SDL_CreateGPUTexture(Handle, &info);
            if (replacement == null)
                throw _Error();

            if (_depth != null)
                SDL_ReleaseGPUTexture(Handle, _depth);
            _depth = replacement;
            _depthSize = (width, height);
        }

        const SDL_GPULoadOp CLEAR = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR;
        const float FAR_DEPTH = 1;
        var color = new SDL_GPUColorTargetInfo { texture = target, clear_color = clear, load_op = CLEAR, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE };
        var depth = new SDL_GPUDepthStencilTargetInfo { texture = _depth, load_op = CLEAR, clear_depth = FAR_DEPTH,
            store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_DONT_CARE, cycle = true };
        var pass = SDL_BeginGPURenderPass(commands, &color, ONE_TARGET, &depth);
        if (pass == null)
            throw _Error();

        try { draw(pass); }
        finally { SDL_EndGPURenderPass(pass); }
    }
}
