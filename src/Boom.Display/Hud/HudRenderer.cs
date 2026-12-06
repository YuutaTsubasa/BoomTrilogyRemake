using System.Numerics;
using System.Runtime.InteropServices;
using Boom.Remake.Display.Scene;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Display.Hud;

public sealed unsafe class HudRenderer : IDisposable
{
    private readonly record struct HudVertex(Vector2 Position, Vector2 Uv, Vector4 Color);
    private const string VERTEX = "hud.vert.spv", FRAGMENT = "hud.frag.spv";
    private const uint ONE = 1, NONE = 0, FIRST = 0, UV_AT = 8, COLOR_AT = 16, UV_LOCATION = 1, COLOR_LOCATION = 2, ATTRIBUTES = 3;
    private const int CORNERS = 6, EMPTY = 0;
    private const nint NO_DATA = 0;
    private static readonly uint SCREEN_BYTES = (uint)Marshal.SizeOf<Vector4>();
    private static readonly uint STRIDE = (uint)Marshal.SizeOf<HudVertex>();
    private readonly VulkanDevice _gpu;
    private SDL_GPUTexture* _atlas;
    private SDL_GPUSampler* _sampler;
    private SDL_GPUGraphicsPipeline* _pipeline;
    private SDL_GPUBuffer* _vertices;
    private uint _capacity;
    public HudFont Font { get; }

    public HudRenderer(VulkanDevice gpu, HudFont font)
    {
        _gpu = gpu;
        Font = font;
        try
        {
            _atlas = SceneUploads.Rgba(gpu, (uint)font.Width, (uint)font.Height, font.Rgba);
            _sampler = _Sampler(gpu);
            _pipeline = _Pipeline(gpu);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Overlay(SDL_GPUCommandBuffer* commands, SDL_GPUTexture* target, uint width, uint height, IReadOnlyList<HudQuad> quads) =>
        _Render(commands, target, width, height, quads, null);

    public void Render(SDL_GPUCommandBuffer* commands, SDL_GPUTexture* target, uint width, uint height, IReadOnlyList<HudQuad> quads, Vector4 clear) =>
        _Render(commands, target, width, height, quads, clear);

    private void _Render(SDL_GPUCommandBuffer* commands, SDL_GPUTexture* target, uint width, uint height, IReadOnlyList<HudQuad> quads, Vector4? clear)
    {
        ObjectDisposedException.ThrowIf(_gpu.Handle == null || _pipeline == null, this);
        var vertices = quads.SelectMany(_Corners).ToArray();
        if (vertices.Length > EMPTY)
            _Upload(commands, MemoryMarshal.AsBytes(vertices.AsSpan()));

        var color = new SDL_GPUColorTargetInfo
        {
            texture = target,
            load_op = clear.HasValue ? SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR : SDL_GPULoadOp.SDL_GPU_LOADOP_LOAD,
            store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
            clear_color = clear is Vector4 fill ? new SDL_FColor { r = fill.X, g = fill.Y, b = fill.Z, a = fill.W } : default
        };
        var pass = SDL_BeginGPURenderPass(commands, &color, ONE, null);
        if (pass == null)
            throw new IOException(SDL_GetError());

        if (vertices.Length > EMPTY)
        {
            var screen = new Vector4(width, height, NONE, NONE);
            SDL_PushGPUVertexUniformData(commands, FIRST, (nint)(&screen), SCREEN_BYTES);
            SDL_BindGPUGraphicsPipeline(pass, _pipeline);
            var binding = new SDL_GPUBufferBinding { buffer = _vertices };
            SDL_BindGPUVertexBuffers(pass, FIRST, &binding, ONE);
            var sampled = new SDL_GPUTextureSamplerBinding { texture = _atlas, sampler = _sampler };
            SDL_BindGPUFragmentSamplers(pass, FIRST, &sampled, ONE);
            SDL_DrawGPUPrimitives(pass, (uint)vertices.Length, ONE, FIRST, FIRST);
        }

        SDL_EndGPURenderPass(pass);
    }

    private static IEnumerable<HudVertex> _Corners(HudQuad quad)
    {
        var topRight = new HudVertex(new(quad.Max.X, quad.Min.Y), new(quad.UvMax.X, quad.UvMin.Y), quad.Color);
        var bottomLeft = new HudVertex(new(quad.Min.X, quad.Max.Y), new(quad.UvMin.X, quad.UvMax.Y), quad.Color);
        var topLeft = new HudVertex(quad.Min, quad.UvMin, quad.Color);
        var bottomRight = new HudVertex(quad.Max, quad.UvMax, quad.Color);
        return [topLeft, topRight, bottomLeft, topRight, bottomRight, bottomLeft];
    }

    private void _Upload(SDL_GPUCommandBuffer* commands, ReadOnlySpan<byte> bytes)
    {
        var size = (uint)bytes.Length;
        if (size > _capacity)
        {
            if (_vertices != null)
                SDL_ReleaseGPUBuffer(_gpu.Handle, _vertices);
            var info = new SDL_GPUBufferCreateInfo { usage = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX, size = size };
            _vertices = SDL_CreateGPUBuffer(_gpu.Handle, &info);
            if (_vertices == null)
                throw new IOException(SDL_GetError());

            _capacity = size;
        }

        var transferInfo = new SDL_GPUTransferBufferCreateInfo { usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD, size = size };
        var transfer = SDL_CreateGPUTransferBuffer(_gpu.Handle, &transferInfo);
        if (transfer == null)
            throw new IOException(SDL_GetError());

        try
        {
            var mapped = SDL_MapGPUTransferBuffer(_gpu.Handle, transfer, false);
            if (mapped == NO_DATA)
                throw new IOException(SDL_GetError());

            bytes.CopyTo(new Span<byte>((void*)mapped, bytes.Length));
            SDL_UnmapGPUTransferBuffer(_gpu.Handle, transfer);
            var copy = SDL_BeginGPUCopyPass(commands);
            var source = new SDL_GPUTransferBufferLocation { transfer_buffer = transfer };
            var destination = new SDL_GPUBufferRegion { buffer = _vertices, size = size };
            SDL_UploadToGPUBuffer(copy, &source, &destination, false);
            SDL_EndGPUCopyPass(copy);
        }
        finally { SDL_ReleaseGPUTransferBuffer(_gpu.Handle, transfer); }
    }

    private static SDL_GPUSampler* _Sampler(VulkanDevice gpu)
    {
        const SDL_GPUSamplerAddressMode CLAMP = SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE;
        var info = new SDL_GPUSamplerCreateInfo { min_filter = SDL_GPUFilter.SDL_GPU_FILTER_LINEAR, mag_filter = SDL_GPUFilter.SDL_GPU_FILTER_LINEAR,
            mipmap_mode = SDL_GPUSamplerMipmapMode.SDL_GPU_SAMPLERMIPMAPMODE_NEAREST, address_mode_u = CLAMP, address_mode_v = CLAMP, address_mode_w = CLAMP };
        var sampler = SDL_CreateGPUSampler(gpu.Handle, &info);
        return sampler != null ? sampler : throw new IOException(SDL_GetError());
    }

    private static SDL_GPUGraphicsPipeline* _Pipeline(VulkanDevice gpu)
    {
        var vertex = ScenePipelines.Shader(gpu, VERTEX, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, NONE, ONE);
        try
        {
            var fragment = ScenePipelines.Shader(gpu, FRAGMENT, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, ONE, NONE);
            try
            {
                var buffer = new SDL_GPUVertexBufferDescription { slot = FIRST, pitch = STRIDE, input_rate = SDL_GPUVertexInputRate.SDL_GPU_VERTEXINPUTRATE_VERTEX };
                var attributes = stackalloc SDL_GPUVertexAttribute[]
                {
                    new() { location = FIRST, buffer_slot = FIRST, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2, offset = FIRST },
                    new() { location = UV_LOCATION, buffer_slot = FIRST, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2, offset = UV_AT },
                    new() { location = COLOR_LOCATION, buffer_slot = FIRST, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT4, offset = COLOR_AT }
                };
                var color = new SDL_GPUColorTargetDescription
                {
                    format = gpu.ColorFormat,
                    blend_state = new SDL_GPUColorTargetBlendState
                    {
                        enable_blend = true,
                        src_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_SRC_ALPHA,
                        dst_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA,
                        color_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD,
                        src_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
                        dst_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA,
                        alpha_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD
                    }
                };
                var info = new SDL_GPUGraphicsPipelineCreateInfo
                {
                    vertex_shader = vertex,
                    fragment_shader = fragment,
                    vertex_input_state = new() { vertex_buffer_descriptions = &buffer, num_vertex_buffers = ONE, vertex_attributes = attributes, num_vertex_attributes = ATTRIBUTES },
                    primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
                    rasterizer_state = new() { cull_mode = SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE, fill_mode = SDL_GPUFillMode.SDL_GPU_FILLMODE_FILL },
                    target_info = new() { color_target_descriptions = &color, num_color_targets = ONE }
                };
                var pipeline = SDL_CreateGPUGraphicsPipeline(gpu.Handle, &info);
                return pipeline != null ? pipeline : throw new IOException(SDL_GetError());
            }
            finally { SDL_ReleaseGPUShader(gpu.Handle, fragment); }
        }
        finally { SDL_ReleaseGPUShader(gpu.Handle, vertex); }
    }

    public void Dispose()
    {
        var device = _gpu.Handle;
        if (device == null)
            return;

        if (_vertices != null)
            SDL_ReleaseGPUBuffer(device, _vertices);
        if (_pipeline != null)
            SDL_ReleaseGPUGraphicsPipeline(device, _pipeline);
        if (_sampler != null)
            SDL_ReleaseGPUSampler(device, _sampler);
        if (_atlas != null)
            SDL_ReleaseGPUTexture(device, _atlas);
        _vertices = null;
        _pipeline = null;
        _sampler = null;
        _atlas = null;
        _capacity = NONE;
    }
}
