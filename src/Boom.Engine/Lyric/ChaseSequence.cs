using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

[method: JsonConstructor]
public readonly record struct ChaseSequenceKey(float Seconds, Vector3 Offset)
{
    [JsonIgnore]
    public bool Valid => float.IsFinite(Seconds) && Seconds >= ChaseSequence.START && float.IsFinite(Offset.X) && float.IsFinite(Offset.Y) && float.IsFinite(Offset.Z);
}

[method: JsonConstructor]
public readonly record struct ChaseSequenceTrack(string Entity, ImmutableArray<ChaseSequenceKey> Keys)
{
    private const int NEXT = 1;

    [JsonIgnore]
    public bool Valid => !string.IsNullOrWhiteSpace(Entity) && !Keys.IsDefaultOrEmpty && Keys.All(key => key.Valid)
        && Keys.Zip(Keys.Skip(NEXT)).All(pair => pair.First.Seconds < pair.Second.Seconds);

    public Vector3 Offset(float seconds)
    {
        var after = Keys.FirstOrDefault(key => key.Seconds >= seconds, Keys[^NEXT]);
        var before = Keys.LastOrDefault(key => key.Seconds <= seconds, Keys[ChaseSequence.FIRST]);
        return after.Seconds <= before.Seconds ? after.Offset
            : Vector3.Lerp(before.Offset, after.Offset, (seconds - before.Seconds) / (after.Seconds - before.Seconds));
    }
}

[method: JsonConstructor]
public readonly record struct ChaseSequence(string Name, ChaseTrigger Trigger, ImmutableArray<ChaseSequenceTrack> Tracks)
{
    internal const float START = 0;
    internal const int FIRST = 0;

    [JsonIgnore]
    public bool Valid => !string.IsNullOrWhiteSpace(Name) && Trigger != null && !Tracks.IsDefaultOrEmpty && Tracks.All(track => track.Valid)
        && Tracks.Select(track => track.Entity).Distinct(StringComparer.Ordinal).Count() == Tracks.Length;

    public IEnumerable<KeyValuePair<string, Vector3>> Pose(float seconds) =>
        Tracks.Select(track => KeyValuePair.Create(track.Entity, track.Offset(seconds)));

    public static ChaseStoryState Start(ChaseStoryState state, ImmutableArray<ChaseSequence> sequences, Vector3 before, Vector3 after)
    {
        var started = state.Sequences ?? ImmutableSortedDictionary.Create<string, int>(StringComparer.Ordinal);
        var entered = sequences.Where(sequence => !started.ContainsKey(sequence.Name) && !sequence.Trigger.Contains(before) && sequence.Trigger.Contains(after))
            .Select(sequence => sequence.Name).ToArray();
        return entered.Length == FIRST ? state : state with { Sequences = started.AddRange(entered.Select(name => KeyValuePair.Create(name, state.Tick))) };
    }
}
