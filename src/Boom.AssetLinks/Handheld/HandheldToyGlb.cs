using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Boom.Remake.Assets.Lyric;

namespace Boom.Remake.Assets.Handheld;

public static class HandheldToyGlb
{
    private const int FIRST = 0, FLOAT = 5126, SHORT = 5123, VERTEX = 34962, INDEX = 34963, ONE = 1;
    private const string VEC2 = "VEC2", VEC3 = "VEC3", VEC4 = "VEC4", SCALAR = "SCALAR", VERSION = "2.0", PNG = "image/png";
    private const string POSITION = "POSITION", NORMAL = "NORMAL", UV = "TEXCOORD_0", COLOR = "COLOR_0";
    private const string OPAQUE = "OPAQUE", BLEND = "BLEND", MASK = "MASK", UNLIT = "KHR_materials_unlit";

    public static void Write(Stream source, long length, string modelName, Stream output) =>
        _Write(CardToyModel.Read(source, length, modelName), output);

    private static void _Write(CardToyModel model, Stream output)
    {
        using var binary = new MemoryStream();
        using var json = new MemoryStream();
        var views = new List<object>();
        var accessors = new List<object>();
        var images = new List<object>();
        var textures = new List<object>();
        var textureIds = model.Textures.ToDictionary(pair => pair.Key, pair =>
        {
            var index = images.Count;
            images.Add(new { bufferView = View(pair.Value), mimeType = PNG });
            textures.Add(new { source = index });
            return index;
        });
        var materials = new List<object>();
        var materialIds = model.Mesh.Parts.Select(part => part.Material).Distinct().ToDictionary(id => id, id =>
        {
            var index = materials.Count;
            var m = model.Materials[id];
            var tint = m.Tint;
            var mode = m.Opaque ? OPAQUE : m.AlphaBlend ? BLEND : MASK;
            var pbr = new { baseColorFactor = new[] { tint.X, tint.Y, tint.Z, tint.W }, metallicFactor = FIRST, roughnessFactor = ONE,
                baseColorTexture = textureIds.TryGetValue(m.DiffuseId, out var texture) ? new { index = texture } : null };
            var extensions = m.Lit ? null : new Dictionary<string, object> { [UNLIT] = new { } };
            materials.Add(new { pbrMetallicRoughness = pbr, alphaMode = mode, doubleSided = true, extensions,
                extras = new { handheldMaterial = id, blendWord = m.BlendWord } });
            return index;
        });
        var primitives = model.Mesh.Parts.Select(p =>
        {
            var material = model.Materials[p.Material];
            var pos = Array.ConvertAll(p.Vertices, v => v.Position);
            var min = pos.Aggregate(Vector3.Min);
            var max = pos.Aggregate(Vector3.Max);
            var attributes = new Dictionary<string, int>
            {
                [POSITION] = Field(pos, VEC3, FLOAT, VERTEX, [min.X, min.Y, min.Z], [max.X, max.Y, max.Z]),
                [NORMAL] = Field(Array.ConvertAll(p.Vertices, v => v.Normal), VEC3, FLOAT, VERTEX),
                [UV] = Field(Array.ConvertAll(p.Vertices, v => v.TexCoord), VEC2, FLOAT, VERTEX),
                [COLOR] = Field(Array.ConvertAll(p.Vertices, v => material.Lit ? new Vector4(Vector3.One, v.Color.W) : v.Color), VEC4, FLOAT, VERTEX)
            };
            return new { attributes, indices = Field(p.Indices, SCALAR, SHORT, INDEX), material = materialIds[p.Material] };
        }).ToArray();
        var matrix = model.Root.Local;
        var nodes = new[] { new { name = model.Root.Name, mesh = FIRST, matrix = new[] { matrix.M11, matrix.M12, matrix.M13, matrix.M14,
            matrix.M21, matrix.M22, matrix.M23, matrix.M24, matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44 } } };
        var used = model.Mesh.Parts.Any(p => !model.Materials[p.Material].Lit) ? new[] { UNLIT } : null;
        var document = new { asset = new { version = VERSION }, scene = FIRST, scenes = new[] { new { nodes = new[] { FIRST } } }, nodes,
            meshes = new[] { new { primitives } }, materials, images = images.Count == FIRST ? null : images,
            textures = textures.Count == FIRST ? null : textures, extensionsUsed = used, buffers = new[] { new { byteLength = binary.Length } }, bufferViews = views, accessors };
        JsonSerializer.Serialize(json, document, AssetLink.JSON);
        GlbContainer.Write(output, json, binary);

        int Field<T>(T[] values, string type, int componentType, int target, float[]? min = null, float[]? max = null) where T : unmanaged
        {
            var bufferView = View(MemoryMarshal.AsBytes(values.AsSpan()), target);
            var index = accessors.Count;
            accessors.Add(new { bufferView, componentType, count = values.Length, type, min, max });
            return index;
        }

        int View(ReadOnlySpan<byte> bytes, int? target = null)
        {
            GlbContainer.Align(binary);
            var index = views.Count;
            views.Add(new { buffer = FIRST, byteOffset = binary.Length, byteLength = bytes.Length, target });
            binary.Write(bytes);
            return index;
        }
    }
}
