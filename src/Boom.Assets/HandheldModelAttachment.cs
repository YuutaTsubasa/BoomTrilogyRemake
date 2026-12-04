using System.Collections.Immutable;

namespace Boom.Remake.Assets;

public sealed record HandheldModelAttachment(string Actor, string Model, string Parent, string? Joint)
{
    private const uint SPAWN = 0x38b9625a, ATTACH = 0x37e1f1c4;
    private const uint MODEL = 0x000107e5, ACTOR = 0x8a93973f, PARENT = 0x93116591, JOINT = 0x00255bf3;
    private const int FIRST_ATTACHMENT = 0;

    public static ImmutableArray<HandheldModelAttachment> ReadFrame(params HandheldScriptNode[] commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        var spawned = new Dictionary<string, string>(StringComparer.Ordinal);
        var attached = new Dictionary<string, (int Order, HandheldModelAttachment Part)>(StringComparer.Ordinal);
        var order = FIRST_ATTACHMENT;
        void Apply(HandheldScriptNode node)
        {
            if (node.Kind is not (SPAWN or ATTACH))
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
