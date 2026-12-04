using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Assets;

public readonly record struct Bone(uint Id, string Name, int Parent, Matrix4x4 LocalBind, Matrix4x4 InverseBind);

public sealed class LyricHeroAsset(Bone[] bones, VertexSkin[] vertices, CryPart[] parts)
{
    public Bone[] Bones { get; } = bones;
    public VertexSkin[] Vertices { get; } = vertices;
    public CryPart[] Parts { get; } = parts;
    public CryClip[]? Clips { get; init; }

    private const string NODES = "nodes", NAME = "name", SKIN = "skin", SKINS = "skins", MARKER = "boomHeroRig", EXTRAS = "extras";
    private const string MESH = "mesh", MESHES = "meshes", PRIMITIVES = "primitives", ATTRIBUTES = "attributes";
    private const string JOINTS = "joints", ID = "jointId", LOCAL = "localBind", INVERSE = "inverseBindMatrices";
    private const string INVERSE_W = "inverseBindW", CHILDREN = "children", MAT4 = "MAT4";
    private const int VERSION = 1, NO_PARENT = -1, EMPTY = 0, FIRST = 0, REMAINING = 1;
    private const float UNIT = 1f, WEIGHT_TOLERANCE = 0.01f;

    public static LyricHeroAsset? Read(string name, ReadOnlyMemory<byte> bytes) => GlbData.Open<LyricHeroAsset?>(name, bytes, data =>
    {
        var nodes = data.Root.GetProperty(NODES);
        var body = nodes.EnumerateArray().Single(node => node.TryGetProperty(SKIN, out _) && node.GetProperty(NAME).GetString() == name);
        if (!body.TryGetProperty(EXTRAS, out var extras) || !extras.TryGetProperty(MARKER, out var marker))
            return null;

        if (marker.GetInt32() != VERSION)
            throw new InvalidDataException("Unsupported Wii U hero rig.");

        var rig = data.Root.GetProperty(SKINS)[body.GetProperty(SKIN).GetInt32()];
        var bones = ReadJoints(data, nodes, rig);
        var mesh = data.Root.GetProperty(MESHES)[body.GetProperty(MESH).GetInt32()];
        if (mesh.GetProperty(NAME).GetString() != name)
            throw new InvalidDataException("Mismatched Wii U hero mesh.");

        var parts = LyricSceneGeometry.Meshes(name, data)[name];
        var count = parts.Select(p => p.Vertices).Distinct().Single().Length;
        var attributes = mesh.GetProperty(PRIMITIVES).EnumerateArray().Select(p => p.GetProperty(ATTRIBUTES));
        var streams = attributes.Select(VertexSkin.Indices).Distinct().ToArray();
        if (streams.Length == EMPTY)
            throw new InvalidDataException("Missing Wii U hero skin.");

        var skin = VertexSkin.Read(data, streams[FIRST], count);
        if (skin.Any(v => v.A >= bones.Length || v.B >= bones.Length || v.C >= bones.Length || v.D >= bones.Length
            || Vector4.Min(v.Weights, Vector4.Zero) != Vector4.Zero
            || !(Math.Abs(Vector4.Dot(v.Weights, Vector4.One) - UNIT) <= WEIGHT_TOLERANCE))
            || streams.Skip(REMAINING).Any(other => !VertexSkin.Read(data, other, count).AsSpan().SequenceEqual(skin)))
            throw new InvalidDataException("Inconsistent Wii U hero skin.");

        return new LyricHeroAsset(bones, skin, parts) { Clips = GlbMotionLibrary.Read(data, extras, rig, bones) };
    });

    internal static Bone[] ReadJoints(GlbData data, JsonElement nodes, JsonElement skin)
    {
        var joints = skin.GetProperty(JOINTS).EnumerateArray().Select(j => j.GetInt32()).ToArray();
        var inverse = data.Read<Matrix4x4>(skin.GetProperty(INVERSE), MAT4, GlbData.FLOAT, joints.Length);
        var parents = Enumerable.Repeat(NO_PARENT, joints.Length).ToArray();
        var slots = joints.Select((node, i) => (node, i)).ToDictionary(j => j.node, j => j.i);
        return joints.Select((node, i) =>
        {
            var joint = nodes[node];
            if (joint.TryGetProperty(CHILDREN, out var children))
                Array.ForEach(children.EnumerateArray().ToArray(), child =>
                {
                    var slot = slots[child.GetInt32()];
                    if (slot <= i || parents[slot] != NO_PARENT)
                        throw new InvalidDataException("Invalid bone hierarchy.");

                    parents[slot] = i;
                });

            var extras = joint.GetProperty(EXTRAS);
            var name = joint.GetProperty(NAME).GetString() ?? throw new InvalidDataException("Missing joint name.");
            return new Bone(extras.GetProperty(ID).GetUInt32(), name, parents[i], GlbData.Packed<Matrix4x4>(extras.GetProperty(LOCAL)),
                inverse[i] with { M44 = extras.GetProperty(INVERSE_W).GetSingle() });
        }).ToArray();
    }
}
