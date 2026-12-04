using System.Numerics;
using System.Runtime.InteropServices;
using Boom.Remake.Assets;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Display.Scene;

public readonly record struct SceneLight(Vector3 Ambient, Vector3 SunDirection, Vector3 SunColor, Vector3 FogColor, float FogStart, float FogEnd);

public readonly record struct SceneView(Matrix4x4 View, Matrix4x4 Projection, Vector3 Eye, SceneLight Light, Vector4 Clear);

public readonly record struct SceneInstance(int Model, Matrix4x4 World);

public sealed unsafe partial class SceneRenderer : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct VertexUniforms(Matrix4x4 ViewProjection, Matrix4x4 Model, Matrix4x4 Normal);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct FragmentUniforms(Vector4 UvTransform, Vector4 Material, Vector4 Ambient, Vector4 SunDirection,
        Vector4 SunColor, Vector4 FogColor, Vector4 Eye);

    private static readonly uint VERTEX_BYTES = (uint)Marshal.SizeOf<VertexUniforms>(), FRAGMENT_BYTES = (uint)Marshal.SizeOf<FragmentUniforms>();
    private const int NONE = 0;
    private const nint NO_HANDLE = 0;
    private const uint FIRST_SLOT = 0, ONE = 1, FIRST_INSTANCE = 0;
    private const float ON = 1f, OFF = 0f;
    private readonly VulkanDevice _gpu;
    private readonly SceneGeometry _geometry;
    private readonly ScenePipelines _pipelines;
    private readonly SDL_GPUBuffer* _vertices;
    private readonly SDL_GPUBuffer* _indices;
    private readonly SDL_GPUSampler* _sampler;
    private readonly nint[] _textures;
    private readonly SDL_GPUTexture* _white;
    private readonly Dictionary<int, SceneVertex[]> _pending = [];
    private bool _disposed;

    public SceneRenderer(VulkanDevice gpu, SceneGeometry geometry)
    {
        _gpu = gpu;
        _geometry = geometry;
        _textures = new nint[geometry.Textures.Count];
        _pipelines = new ScenePipelines(gpu);
        try
        {
            var vertices = CollectionsMarshal.AsSpan(geometry.Vertices);
            var indices = CollectionsMarshal.AsSpan(geometry.Indices);
            _vertices = SceneUploads.Buffer(gpu, SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX, MemoryMarshal.AsBytes(vertices));
            _indices = SceneUploads.Buffer(gpu, SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_INDEX, MemoryMarshal.AsBytes(indices));
            _sampler = SceneUploads.Sampler(gpu);
            _white = SceneUploads.White(gpu);
            Array.ForEach(Enumerable.Range(NONE, geometry.Textures.Count).ToArray(), index => _textures[index] = (nint)SceneUploads.Texture(gpu, geometry.Textures[index]));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public static Matrix4x4 NormalMatrix(Matrix4x4 world)
    {
        var linear = world with { M41 = OFF, M42 = OFF, M43 = OFF };
        return Matrix4x4.Invert(linear, out var inverse) ? Matrix4x4.Transpose(inverse) : linear;
    }

    public void Pose(int model, SceneVertex[] vertices)
    {
        if (vertices.Length != _geometry.Models[model].VertexCount)
            throw new ArgumentException("The posed vertices do not match the model.", nameof(vertices));

        _pending[model] = vertices;
    }

    public void Render(SDL_GPUCommandBuffer* commands, SDL_GPUTexture* target, uint width, uint height, SceneView view, IReadOnlyList<SceneInstance> instances)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _Flush(commands);
        var viewProjection = view.View * view.Projection;
        var frustum = SceneFrustum.From(viewProjection);
        var visible = instances.Where(instance => frustum.Contains(_geometry.Models[instance.Model], instance.World)).ToArray();
        var light = view.Light;
        var clear = new SDL_FColor { r = view.Clear.X, g = view.Clear.Y, b = view.Clear.Z, a = view.Clear.W };
        _gpu.RenderDepth(commands, target, width, height, clear, pass =>
        {
            var vertexBinding = new SDL_GPUBufferBinding { buffer = _vertices };
            var indexBinding = new SDL_GPUBufferBinding { buffer = _indices };
            SDL_BindGPUVertexBuffers(pass, FIRST_SLOT, &vertexBinding, ONE);
            SDL_BindGPUIndexBuffer(pass, &indexBinding, SDL_GPUIndexElementSize.SDL_GPU_INDEXELEMENTSIZE_32BIT);
            SDL_BindGPUGraphicsPipeline(pass, _pipelines.Opaque);
            Array.ForEach(visible, instance => _Draw(commands, pass, instance, viewProjection, view, light, blended: false));
            SDL_BindGPUGraphicsPipeline(pass, _pipelines.Blended);
            Array.ForEach(visible, instance => _Draw(commands, pass, instance, viewProjection, view, light, blended: true));
        });
    }

    private void _Draw(SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, SceneInstance instance, Matrix4x4 viewProjection,
        SceneView view, SceneLight light, bool blended)
    {
        var model = _geometry.Models[instance.Model];
        var parts = model.Parts.Where(part => part.Look.Blend == blended).ToArray();
        if (parts.Length == NONE)
            return;

        var transform = new VertexUniforms(viewProjection, instance.World, NormalMatrix(instance.World));
        SDL_PushGPUVertexUniformData(commands, FIRST_SLOT, (nint)(&transform), VERTEX_BYTES);
        Array.ForEach(parts, part =>
        {
            var texture = part.Texture == SceneGeometry.NO_TEXTURE ? _white : (SDL_GPUTexture*)_textures[part.Texture];
            var binding = new SDL_GPUTextureSamplerBinding { texture = texture, sampler = _sampler };
            SDL_BindGPUFragmentSamplers(pass, FIRST_SLOT, &binding, ONE);
            var look = part.Look;
            var surface = new FragmentUniforms(look.UvTransform, new(look.Cutout, look.Lit ? ON : OFF, look.Blend ? ON : OFF, look.Opacity),
                new(light.Ambient, ON), new(Vector3.Normalize(light.SunDirection), OFF), new(light.SunColor, ON),
                new(light.FogColor, light.FogStart), new(view.Eye, light.FogEnd));
            SDL_PushGPUFragmentUniformData(commands, FIRST_SLOT, (nint)(&surface), FRAGMENT_BYTES);
            SDL_DrawGPUIndexedPrimitives(pass, (uint)part.IndexCount, ONE, (uint)part.FirstIndex, part.VertexOffset, FIRST_INSTANCE);
        });
    }

    private void _Flush(SDL_GPUCommandBuffer* commands)
    {
        if (_pending.Count == NONE)
            return;

        var uploads = _pending.Select(pair => (Offset: _geometry.Models[pair.Key].VertexOffset, Vertices: pair.Value)).ToArray();
        _pending.Clear();
        SceneUploads.Vertices(_gpu, commands, _vertices, uploads);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        var device = _gpu.Handle;
        if (device == null)
            return;

        Array.ForEach(_textures.Where(texture => texture != NO_HANDLE).ToArray(), texture => SDL_ReleaseGPUTexture(device, (SDL_GPUTexture*)texture));
        if (_white != null)
            SDL_ReleaseGPUTexture(device, _white);
        if (_sampler != null)
            SDL_ReleaseGPUSampler(device, _sampler);
        if (_vertices != null)
            SDL_ReleaseGPUBuffer(device, _vertices);
        if (_indices != null)
            SDL_ReleaseGPUBuffer(device, _indices);
        _pipelines.Dispose();
    }
}
