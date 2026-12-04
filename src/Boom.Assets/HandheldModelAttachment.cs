using System.Collections.Immutable;

namespace Boom.Remake.Assets;

public sealed record HandheldModelAttachment(string Actor, string Model, string Parent, string? Joint)
{
    private static readonly uint SPAWN = HandheldNameHash.Compute("SpawnObject"), ATTACH = HandheldNameHash.Compute("AttachObject");
    private static readonly uint MODEL = HandheldNameHash.Compute("Def"), ACTOR = HandheldNameHash.Compute("Object"), PARENT = HandheldNameHash.Compute("Target"), JOINT = HandheldNameHash.Compute("Part");
    private const int FIRST_ATTACHMENT = 0;

    public static ImmutableArray<HandheldModelAttachment> ReadFrame(params HandheldScriptNode[] commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        var spawned = new Dictionary<string, string>(StringComparer.Ordinal);
        var attached = new Dictionary<string, (int Order, HandheldModelAttachment Part)>(StringComparer.Ordinal);
        var order = FIRST_ATTACHMENT;
        void Apply(HandheldScriptNode node)
        {
            if (node.Kind != SPAWN && node.Kind != ATTACH)
                return;

            var actor = Required(ACTOR);
            if (node.Kind == SPAWN)
            {
                spawned[actor] = Required(MODEL);
                attached.Remove(actor);
            }
            else if (spawned.TryGetValue(actor, out var model))
                attached[actor] = (order++, new(actor, model, Required(PARENT), Text(JOINT)));

            string? Text(uint key) => node.Attributes.FirstOrDefault(a => a.Key == key)?.Text;
            string Required(uint key) => Text(key) ?? throw new InvalidDataException($"Missing model attachment field {key:x8}.");
        }
        Array.ForEach(commands, Apply);

        return [.. attached.Values.OrderBy(a => a.Order).Select(a => a.Part)];
    }
}
