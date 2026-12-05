using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Display.Scene;

internal sealed unsafe class ScenePipelines : IDisposable
{
    private const string VERTEX = "mesh.vert.spv", FRAGMENT = "mesh.frag.spv";
    private const uint ONE = 1, NONE = 0, FIRST = 0, POSITION_AT = 0, NORMAL_AT = 12, UV_AT = 24, NORMAL_LOCATION = 1, UV_LOCATION = 2;
    private const nint NO_PIPELINE = 0;
    private static readonly uint STRIDE = (uint)Marshal.SizeOf<SceneVertex>();
    private static readonly byte[] ENTRY = "main\0"u8.ToArray();
    private readonly VulkanDevice _gpu;
    public SDL_GPUGraphicsPipeline* Opaque { get; }
    public SDL_GPUGraphicsPipeline* Blended { get; }

    public ScenePipelines(VulkanDevice gpu)
    {
        _gpu = gpu;
        var vertex = Shader(gpu, VERTEX, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, NONE, ONE);
        try
        {
            var fragment = Shader(gpu, FRAGMENT, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, ONE, ONE);
            try
            {
                Opaque = _Create(vertex, fragment, VulkanDevice.OpaqueDepth, blend: false);
                var translucent = VulkanDevice.OpaqueDepth;
                translucent.enable_depth_write = false;
                Blended = _Create(vertex, fragment, translucent, blend: true);
            }
            finally { SDL_ReleaseGPUShader(gpu.Handle, fragment); }
        }
        catch
        {
            Dispose();
            throw;
        }
        finally { SDL_ReleaseGPUShader(gpu.Handle, vertex); }
    }

    private SDL_GPUGraphicsPipeline* _Create(SDL_GPUShader* vertex, SDL_GPUShader* fragment, SDL_GPUDepthStencilState depth, bool blend)
    {
        var buffer = new SDL_GPUVertexBufferDescription { slot = FIRST, pitch = STRIDE,
            input_rate = SDL_GPUVertexInputRate.SDL_GPU_VERTEXINPUTRATE_VERTEX };
        var attributes = stackalloc SDL_GPUVertexAttribute[]
        {
            new() { location = FIRST, buffer_slot = FIRST, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3, offset = POSITION_AT },
            new() { location = NORMAL_LOCATION, buffer_slot = FIRST, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3, offset = NORMAL_AT },
            new() { location = UV_LOCATION, buffer_slot = FIRST, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2, offset = UV_AT }
        };
        const uint ATTRIBUTES = 3;
        var color = new SDL_GPUColorTargetDescription { format = _gpu.ColorFormat };
        if (blend)
            color.blend_state = new SDL_GPUColorTargetBlendState
            {
                enable_blend = true,
                src_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_SRC_ALPHA,
                dst_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA,
                color_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD,
                src_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
                dst_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA,
                alpha_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD
            };
        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vertex,
            fragment_shader = fragment,
            vertex_input_state = new() { vertex_buffer_descriptions = &buffer, num_vertex_buffers = ONE, vertex_attributes = attributes, num_vertex_attributes = ATTRIBUTES },
            primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
            rasterizer_state = new() { cull_mode = SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE, fill_mode = SDL_GPUFillMode.SDL_GPU_FILLMODE_FILL },
            depth_stencil_state = depth,
            target_info = new() { color_target_descriptions = &color, num_color_targets = ONE, has_depth_stencil_target = true, depth_stencil_format = _gpu.DepthFormat }
        };
        var pipeline = SDL_CreateGPUGraphicsPipeline(_gpu.Handle, &info);
        return pipeline != null ? pipeline : throw new IOException(SDL_GetError());
    }

    internal static SDL_GPUShader* Shader(VulkanDevice gpu, string name, SDL_GPUShaderStage stage, uint samplers, uint uniforms)
    {
        using var resource = typeof(ScenePipelines).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing embedded shader {name}.");
        var bytes = new byte[resource.Length];
        resource.ReadExactly(bytes);
        fixed (byte* code = bytes, entry = ENTRY)
        {
            var info = new SDL_GPUShaderCreateInfo { code = code, code_size = (nuint)bytes.Length, entrypoint = entry,
                format = VulkanDevice.SHADER_FORMAT, stage = stage, num_samplers = samplers, num_uniform_buffers = uniforms };
            var shader = SDL_CreateGPUShader(gpu.Handle, &info);
            return shader != null ? shader : throw new IOException(SDL_GetError());
        }
    }

    public void Dispose()
    {
        Array.ForEach([(nint)Opaque, (nint)Blended], pipeline =>
        {
            if (_gpu.Handle != null && pipeline != NO_PIPELINE)
                SDL_ReleaseGPUGraphicsPipeline(_gpu.Handle, (SDL_GPUGraphicsPipeline*)pipeline);
        });
    }
}
