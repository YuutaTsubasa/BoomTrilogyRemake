using System.Runtime.InteropServices;
using Boom.Remake.Assets;
using Boom.Remake.Images;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Display.Scene;

internal static unsafe class SceneUploads
{
    private delegate void Copy(SDL_GPUCopyPass* copy, SDL_GPUTransferBuffer* transfer);
    private const uint ONE = 1, WHITE_SIZE = 1;
    private const int START = 0, MINIMUM_BYTES = sizeof(int);
    private static readonly int STRIDE = Marshal.SizeOf<SceneVertex>();
    private const nint NO_DATA = 0;
    private const float MAX_ANISOTROPY = 8f;
    private static readonly byte[] WHITE = [byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue];

    public static SDL_GPUBuffer* Buffer(VulkanDevice gpu, SDL_GPUBufferUsageFlags usage, ReadOnlySpan<byte> bytes)
    {
        var info = new SDL_GPUBufferCreateInfo { usage = usage, size = checked((uint)Math.Max(bytes.Length, MINIMUM_BYTES)) };
        var buffer = SDL_CreateGPUBuffer(gpu.Handle, &info);
        if (buffer == null)
            throw new IOException(SDL_GetError());

        var length = (uint)bytes.Length;
        _Submit(gpu, bytes, (copy, transfer) =>
        {
            var source = new SDL_GPUTransferBufferLocation { transfer_buffer = transfer };
            var destination = new SDL_GPUBufferRegion { buffer = buffer, size = length };
            SDL_UploadToGPUBuffer(copy, &source, &destination, false);
        });
        return buffer;
    }

    public static void Vertices(VulkanDevice gpu, SDL_GPUCommandBuffer* commands, SDL_GPUBuffer* buffer, (int Offset, SceneVertex[] Vertices)[] uploads)
    {
        var starts = uploads.Select(upload => upload.Vertices.Length * STRIDE).Aggregate(new List<int> { START }, (list, length) =>
        {
            list.Add(list[^(int)ONE] + length);
            return list;
        });
        var total = starts[^(int)ONE];
        var info = new SDL_GPUTransferBufferCreateInfo { usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD, size = (uint)total };
        var transfer = SDL_CreateGPUTransferBuffer(gpu.Handle, &info);
        if (transfer == null)
            throw new IOException(SDL_GetError());

        try
        {
            var mapped = SDL_MapGPUTransferBuffer(gpu.Handle, transfer, false);
            if (mapped == NO_DATA)
                throw new IOException(SDL_GetError());

            Array.ForEach(Enumerable.Range(START, uploads.Length).ToArray(), i =>
                MemoryMarshal.AsBytes(uploads[i].Vertices.AsSpan()).CopyTo(new Span<byte>((void*)(mapped + starts[i]), total - starts[i])));
            SDL_UnmapGPUTransferBuffer(gpu.Handle, transfer);
            var copy = SDL_BeginGPUCopyPass(commands);
            Array.ForEach(Enumerable.Range(START, uploads.Length).ToArray(), i =>
            {
                var source = new SDL_GPUTransferBufferLocation { transfer_buffer = transfer, offset = (uint)starts[i] };
                var destination = new SDL_GPUBufferRegion { buffer = buffer, offset = (uint)(uploads[i].Offset * STRIDE), size = (uint)(starts[i + (int)ONE] - starts[i]) };
                SDL_UploadToGPUBuffer(copy, &source, &destination, false);
            });
            SDL_EndGPUCopyPass(copy);
        }
        finally { SDL_ReleaseGPUTransferBuffer(gpu.Handle, transfer); }
    }

    public static SDL_GPUTexture* Texture(VulkanDevice gpu, LyricDiffuseImage image)
    {
        if (!image.IsDds)
            return _Png(gpu, image);

        var dds = DdsImage.Read(image.Bytes);
        var format = dds.Format switch
        {
            BlockFormat.Bc1 => SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_BC1_RGBA_UNORM,
            BlockFormat.Bc2 => SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_BC2_RGBA_UNORM,
            _ => SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_BC3_RGBA_UNORM
        };
        var texture = _Create(gpu, format, (uint)dds.Width, (uint)dds.Height, (uint)dds.Levels.Length);
        var first = dds.Levels.First().Offset;
        var last = dds.Levels.Last();
        _Submit(gpu, dds.Bytes.Span[first..(last.Offset + last.Length)], (copy, transfer) => Array.ForEach(dds.Levels.Select((level, mip) => (level, mip)).ToArray(), item =>
        {
            var source = new SDL_GPUTextureTransferInfo { transfer_buffer = transfer, offset = (uint)(item.level.Offset - first) };
            var region = new SDL_GPUTextureRegion { texture = texture, mip_level = (uint)item.mip, w = (uint)item.level.Width, h = (uint)item.level.Height, d = ONE };
            SDL_UploadToGPUTexture(copy, &source, &region, false);
        }));
        return texture;
    }

    private static SDL_GPUTexture* _Png(VulkanDevice gpu, LyricDiffuseImage image)
    {
        RgbaImage decoded;
        try
        {
            decoded = PngImage.Decode(image.Bytes.Span);
        }
        catch (IOException error)
        {
            throw new InvalidDataException($"Invalid PNG scene texture: {image.Name}.", error);
        }

        return Rgba(gpu, (uint)decoded.Width, (uint)decoded.Height, decoded.Rgba);
    }

    public static SDL_GPUTexture* White(VulkanDevice gpu) => Rgba(gpu, WHITE_SIZE, WHITE_SIZE, WHITE);

    public static SDL_GPUTexture* Rgba(VulkanDevice gpu, uint width, uint height, ReadOnlySpan<byte> pixels)
    {
        var texture = _Create(gpu, SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM, width, height, ONE);
        try
        {
            _Submit(gpu, pixels, (copy, transfer) =>
            {
                var source = new SDL_GPUTextureTransferInfo { transfer_buffer = transfer };
                var region = new SDL_GPUTextureRegion { texture = texture, w = width, h = height, d = ONE };
                SDL_UploadToGPUTexture(copy, &source, &region, false);
            });
        }
        catch
        {
            SDL_ReleaseGPUTexture(gpu.Handle, texture);
            throw;
        }

        return texture;
    }

    public static SDL_GPUSampler* Sampler(VulkanDevice gpu)
    {
        const SDL_GPUSamplerAddressMode REPEAT = SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_REPEAT;
        const float NO_LIMIT = 1000f;
        var info = new SDL_GPUSamplerCreateInfo { min_filter = SDL_GPUFilter.SDL_GPU_FILTER_LINEAR, mag_filter = SDL_GPUFilter.SDL_GPU_FILTER_LINEAR,
            mipmap_mode = SDL_GPUSamplerMipmapMode.SDL_GPU_SAMPLERMIPMAPMODE_LINEAR, address_mode_u = REPEAT, address_mode_v = REPEAT, address_mode_w = REPEAT,
            max_anisotropy = MAX_ANISOTROPY, enable_anisotropy = true, max_lod = NO_LIMIT };
        var sampler = SDL_CreateGPUSampler(gpu.Handle, &info);
        return sampler != null ? sampler : throw new IOException(SDL_GetError());
    }

    private static SDL_GPUTexture* _Create(VulkanDevice gpu, SDL_GPUTextureFormat format, uint width, uint height, uint levels)
    {
        var info = new SDL_GPUTextureCreateInfo { type = SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D, format = format, width = width, height = height,
            layer_count_or_depth = ONE, num_levels = levels, usage = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER };
        var texture = SDL_CreateGPUTexture(gpu.Handle, &info);
        return texture != null ? texture : throw new IOException(SDL_GetError());
    }

    private static void _Submit(VulkanDevice gpu, ReadOnlySpan<byte> bytes, Copy upload)
    {
        var info = new SDL_GPUTransferBufferCreateInfo { usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD,
            size = checked((uint)Math.Max(bytes.Length, MINIMUM_BYTES)) };
        var transfer = SDL_CreateGPUTransferBuffer(gpu.Handle, &info);
        if (transfer == null)
            throw new IOException(SDL_GetError());

        try
        {
            var mapped = SDL_MapGPUTransferBuffer(gpu.Handle, transfer, false);
            if (mapped == NO_DATA)
                throw new IOException(SDL_GetError());

            bytes.CopyTo(new Span<byte>((void*)mapped, bytes.Length));
            SDL_UnmapGPUTransferBuffer(gpu.Handle, transfer);
            var commands = SDL_AcquireGPUCommandBuffer(gpu.Handle);
            if (commands == null)
                throw new IOException(SDL_GetError());

            var copy = SDL_BeginGPUCopyPass(commands);
            upload(copy, transfer);
            SDL_EndGPUCopyPass(copy);
            if (!SDL_SubmitGPUCommandBuffer(commands))
                throw new IOException(SDL_GetError());
        }
        finally { SDL_ReleaseGPUTransferBuffer(gpu.Handle, transfer); }
    }
}
