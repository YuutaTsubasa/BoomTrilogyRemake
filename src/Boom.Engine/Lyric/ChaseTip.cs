using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

[method: JsonConstructor]
public readonly record struct ChaseTip(string Key, string Text, ChaseTrigger Trigger, int HideTicks)
{
    private const int NONE = 0;

    [JsonIgnore]
    public bool Valid => !string.IsNullOrWhiteSpace(Key) && !string.IsNullOrWhiteSpace(Text) && Trigger != null && HideTicks > NONE;

    public bool Enter(Vector3 before, Vector3 after) => !Trigger.Contains(before) && Trigger.Contains(after);

    public static ChaseStoryState Step(ChaseStoryState state, ImmutableArray<ChaseTip> tips, Vector3 before, Vector3 after)
    {
        var pending = state.TipHides.IsDefault ? [] : state.TipHides;
        var shown = tips.Where(tip => tip.Enter(before, after)).ToArray();
        var hides = pending.Where(tick => tick > state.Tick).Concat(shown.Select(tip => checked(state.Tick + tip.HideTicks))).Order().ToImmutableArray();
        var tip = shown.Select(tip => tip.Key).LastOrDefault() ?? (pending.Any(tick => tick <= state.Tick) ? null : state.Tip);
        return state with { Tip = tip, TipHides = hides.IsEmpty ? default : hides };
    }
}
