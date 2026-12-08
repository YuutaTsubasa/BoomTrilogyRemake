using System.Numerics;
using System.Runtime.InteropServices;
using Boom.Remake.Assets;

namespace Boom.Remake.Display.Scene;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct SceneVertex(Vector3 Position, Vector3 Normal, Vector2 Uv, Vector4 Color)
{
    public SceneVertex(Vector3 position, Vector3 normal, Vector2 uv) : this(position, normal, uv, Vector4.One) { }
}

public enum SceneComposite { Opaque, Alpha, Additive }

public readonly record struct SurfaceLook(float Cutout, bool Lit, SceneComposite Composite, Vector4 Tint, Vector4 UvTransform, bool CullBack = false)
{
    private const float NONE = 0f, OPAQUE = 1f;

    public static SurfaceLook From(LyricSurface? surface)
    {
        var look = surface ?? new(NONE, Vector2.One, Vector2.Zero, null, NONE, null);
        var blend = look.Glass.HasValue || look.Water != null || look.Beam > NONE;
        var opacity = look.Glass ?? OPAQUE;
        return new(blend ? NONE : look.Cutout, look.Lit, blend ? SceneComposite.Alpha : SceneComposite.Opaque, new(Vector3.One, opacity),
            new(look.Scale, look.Offset.X, look.Offset.Y));
    }
}

public readonly record struct ScenePart(int FirstIndex, int IndexCount, int VertexOffset, int Texture, SurfaceLook Look, Vector3 Center);

public readonly record struct SceneModel(ScenePart[] Parts, int VertexOffset, int VertexCount, Vector3 Center, float Radius);

public sealed class SceneGeometry
{
    public const int NO_TEXTURE = -1;
    private const int EMPTY = 0;
    private const float HALF = .5f;
    private readonly Dictionary<string, int> _textureIds = new(StringComparer.OrdinalIgnoreCase);
    public List<SceneVertex> Vertices { get; } = [];
    public List<uint> Indices { get; } = [];
    public List<SceneModel> Models { get; } = [];
    public List<LyricDiffuseImage> Textures { get; } = [];

    public int Add(IReadOnlyList<CryPart> parts, Func<CryPart, SurfaceLook>? surface = null)
    {
        var start = Vertices.Count;
        var ranges = new Dictionary<(Vector3[] Positions, Vector3[] Normals, Vector2[] Uv, Vector4[]? Colors), int>();
        var drawn = parts.Where(part => part.Indices.Length > EMPTY).Select(part =>
        {
            var key = (part.Vertices, part.Normals, part.Uv, part.Colors);
            if (!ranges.TryGetValue(key, out var offset))
            {
                offset = Vertices.Count - start;
                ranges.Add(key, offset);
                Vertices.AddRange(part.Vertices.Select((position, i) => new SceneVertex(position, part.Normals[i], part.Uv[i], part.Colors?[i] ?? Vector4.One)));
            }

            var first = Indices.Count;
            Indices.AddRange(part.Indices.Select(index => (uint)index));
            var look = surface?.Invoke(part) ?? SurfaceLook.From(part.Surface);
            var center = look.Composite != SceneComposite.Opaque ? _PartCenter(part) : Vector3.Zero;
            return new ScenePart(first, part.Indices.Length, start + offset, _Texture(part.DiffuseImage), look, center);
        }).ToArray();

        var points = Vertices.Skip(start).Select(vertex => vertex.Position).ToArray();
        var low = points.Length == EMPTY ? Vector3.Zero : points.Aggregate(Vector3.Min);
        var high = points.Length == EMPTY ? Vector3.Zero : points.Aggregate(Vector3.Max);
        var id = Models.Count;
        Models.Add(new(drawn, start, Vertices.Count - start, (low + high) * HALF, (high - low).Length() * HALF));
        return id;
    }

    private static Vector3 _PartCenter(CryPart part)
    {
        var bounds = part.Indices.Aggregate((Low: new Vector3(float.PositiveInfinity), High: new Vector3(float.NegativeInfinity)),
            (box, index) => (Vector3.Min(box.Low, part.Vertices[index]), Vector3.Max(box.High, part.Vertices[index])));
        return bounds.Low * HALF + bounds.High * HALF;
    }

    private int _Texture(LyricDiffuseImage? image)
    {
        if (image == null)
            return NO_TEXTURE;

        if (_textureIds.TryGetValue(image.Name, out var id))
            return id;

        id = Textures.Count;
        Textures.Add(image);
        _textureIds.Add(image.Name, id);
        return id;
    }
}
