using Boom.Remake.Display;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;

namespace Boom.Display.Checks;

[TestClass]
public sealed unsafe class VulkanDepthChecks
{
    private const uint ONE = 1, TRIANGLE = 3, RED_FIRST = 0, GREEN_FIRST = TRIANGLE;
    private const int RGBA = 4, FIRST_PIXEL = 0;
    private const string SHADERS = "BOOM_DEPTH_SHADER_DIR", VERT = "crossing.vert.spv", FRAG = "crossing.frag.spv";

    private static readonly byte[] ENTRY = "main\0"u8.ToArray();
    private static readonly byte[] RED_PIXEL = [byte.MaxValue, byte.MinValue, byte.MinValue, byte.MaxValue];
    private static readonly byte[] GREEN_PIXEL = [byte.MinValue, byte.MaxValue, byte.MinValue, byte.MaxValue];
    private const uint FIRST_INSTANCE = 0;
    private const nint NULL_DATA = 0;

    [TestMethod]
    public void CrossingTrianglesKeepTheNearestSurfaceAcrossDrawOrderAndResize()
    {
        const string VIDEO = "BOOM_VULKAN_TEST_VIDEO", SKIP = "Set BOOM_VULKAN_TEST_VIDEO and BOOM_DEPTH_SHADER_DIR for software Vulkan.";
        var directory = Environment.GetEnvironmentVariable(SHADERS);
        var driver = Environment.GetEnvironmentVariable(VIDEO);
        if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(driver))
            Assert.Inconclusive(SKIP);

        var previous = SDL_GetHint(SDL_HINT_VIDEO_DRIVER);
        const SDL_HintPriority PRIORITY = SDL_HintPriority.SDL_HINT_OVERRIDE;
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, driver, PRIORITY));
        try { _Check(directory); }
        finally
        {
            if (previous == null)
                SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
            else
                SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, previous, PRIORITY);
        }
    }

    private static void _Check(string directory)
    {
        const uint SMALL = 8, WIDE = 32, SHORT = 12;
        Assert.IsTrue(SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO), SDL_GetError());
        try
        {
            using var gpu = new VulkanDevice(null);
            var pipeline = _Pipeline(gpu, directory);
            try
            {
                Array.ForEach(new[] { (SMALL, SMALL), (WIDE, SHORT), (SMALL, SMALL) }, size =>
                {
                    var first = _Capture(gpu, pipeline, size, [RED_FIRST, GREEN_FIRST]);
                    CollectionAssert.AreEqual(first, _Capture(gpu, pipeline, size, [GREEN_FIRST, RED_FIRST]));
                    Assert.IsTrue(first.AsSpan(FIRST_PIXEL, RGBA).SequenceEqual(RED_PIXEL));
                    Assert.IsTrue(first.AsSpan(^RGBA).SequenceEqual(GREEN_PIXEL));
                    var next = _Capture(gpu, pipeline, size, [GREEN_FIRST]);
                    Assert.IsTrue(next.AsSpan(FIRST_PIXEL, RGBA).SequenceEqual(GREEN_PIXEL));
                    Assert.IsTrue(next.AsSpan(^RGBA).SequenceEqual(GREEN_PIXEL));
                });
            }
            finally { SDL_ReleaseGPUGraphicsPipeline(gpu.Handle, pipeline); }
        }
        finally { SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO); }
    }

    private static SDL_GPUGraphicsPipeline* _Pipeline(VulkanDevice gpu, string directory)
    {
        var vertex = Shader(VERT, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX);
        try
        {
            var fragment = Shader(FRAG, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT);
            try
            {
                var color = new SDL_GPUColorTargetDescription { format = gpu.ColorFormat };
                var info = new SDL_GPUGraphicsPipelineCreateInfo { vertex_shader = vertex, fragment_shader = fragment,
                    depth_stencil_state = VulkanDevice.OpaqueDepth,
                    target_info = new() { color_target_descriptions = &color, num_color_targets = ONE,
                        has_depth_stencil_target = true, depth_stencil_format = gpu.DepthFormat } };
                var pipeline = SDL_CreateGPUGraphicsPipeline(gpu.Handle, &info);
                return pipeline != null ? pipeline : throw new IOException(SDL_GetError());
            }
            finally { SDL_ReleaseGPUShader(gpu.Handle, fragment); }
        }
        finally { SDL_ReleaseGPUShader(gpu.Handle, vertex); }

        SDL_GPUShader* Shader(string name, SDL_GPUShaderStage stage)
        {
            var bytes = File.ReadAllBytes(Path.Combine(directory, name));
            fixed (byte* code = bytes, entry = ENTRY)
            {
                var info = new SDL_GPUShaderCreateInfo { code = code, code_size = (nuint)bytes.Length,
                    entrypoint = entry, format = VulkanDevice.SHADER_FORMAT, stage = stage };
                var shader = SDL_CreateGPUShader(gpu.Handle, &info);
                return shader != null ? shader : throw new IOException(SDL_GetError());
            }
        }
    }

    private static byte[] _Capture(VulkanDevice gpu, SDL_GPUGraphicsPipeline* pipeline, (uint Width, uint Height) size, uint[] firstVertices)
    {
        var targetInfo = new SDL_GPUTextureCreateInfo { width = size.Width, height = size.Height, num_levels = ONE, layer_count_or_depth = ONE,
            format = gpu.ColorFormat, usage = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET };
        var target = SDL_CreateGPUTexture(gpu.Handle, &targetInfo);
        if (target == null)
            throw new IOException(SDL_GetError());

        try
        {
            var transferInfo = new SDL_GPUTransferBufferCreateInfo { size = size.Width * size.Height * RGBA, usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD };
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
                    gpu.RenderDepth(commands, target, size.Width, size.Height, default, pass =>
                    {
                        SDL_BindGPUGraphicsPipeline(pass, pipeline);
                        Array.ForEach(firstVertices, first => SDL_DrawGPUPrimitives(pass, TRIANGLE, ONE, first, FIRST_INSTANCE));
                    });
                    var copy = SDL_BeginGPUCopyPass(commands);
                    var source = new SDL_GPUTextureRegion { texture = target, w = size.Width, h = size.Height, d = ONE };
                    var destination = new SDL_GPUTextureTransferInfo { transfer_buffer = transfer };
                    SDL_DownloadFromGPUTexture(copy, &source, &destination);
                    SDL_EndGPUCopyPass(copy);
                }
                catch { SDL_CancelGPUCommandBuffer(commands); throw; }

                var fence = SDL_SubmitGPUCommandBufferAndAcquireFence(commands);
                if (fence == null)
                    throw new IOException(SDL_GetError());

                try { Assert.IsTrue(SDL_WaitForGPUFences(gpu.Handle, true, &fence, ONE), SDL_GetError()); }
                finally { SDL_ReleaseGPUFence(gpu.Handle, fence); }

                var data = SDL_MapGPUTransferBuffer(gpu.Handle, transfer, false);
                if (data == NULL_DATA)
                    throw new IOException(SDL_GetError());

                try { return new ReadOnlySpan<byte>((void*)data, checked((int)transferInfo.size)).ToArray(); }
                finally { SDL_UnmapGPUTransferBuffer(gpu.Handle, transfer); }
            }
            finally { SDL_ReleaseGPUTransferBuffer(gpu.Handle, transfer); }
        }
        finally { SDL_ReleaseGPUTexture(gpu.Handle, target); }
    }
}
