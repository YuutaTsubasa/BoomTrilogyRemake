namespace Boom.Remake.Engine;

public static class FireIcePerfectCredit
{
    private const string ZONE_A = "/ZoneA", ZONE_B = "/ZoneB", HOVER = "Hovercraft", SUB = "MiniSub", PAINTING = "PaintingItemPod";
    private const string HAMMER = "HammerItemPod", JUNK = "JunkItemPod";
    private const int NONE = 0, ONE = 1, MAIN_MATERIALS = 3, PAIRED_STAGES = 20;
    private const float TICKS_PER_SECOND = 60f;
    private static readonly HashSet<string> COMPLETION_ONLY = ["Thunder07/ZoneA", "Thunder08/ZoneA", "Thunder09/ZoneA",
        "Thunder10/ZoneA", "Thunder11/ZoneA", "Thunder12/ZoneA"];

    public static bool CompleteTable(IEnumerable<string> stages)
    {
        var names = stages.ToHashSet(StringComparer.Ordinal);
        return names.Count == FireIceCompletion.LEVELS && COMPLETION_ONLY.IsSubsetOf(names) && names.Count(stage =>
            stage.EndsWith(ZONE_A, StringComparison.Ordinal) && names.Contains(stage[..^ZONE_A.Length] + ZONE_B)) == PAIRED_STAGES;
    }

    public static FireIceLevelGoals? Goal(string stage, Func<string, (uint Rings, float Seconds)?> target, IEnumerable<string> placed)
    {
        if (target(stage) is not {} goal || !float.IsFinite(goal.Seconds) || goal.Seconds < NONE)
            return null;

        var second = stage.EndsWith(ZONE_A, StringComparison.Ordinal) ? stage[..^ZONE_A.Length] + ZONE_B : null;
        var partner = second != null && target(second).HasValue ? second : null;
        var material = partner == null ? NONE : MAIN_MATERIALS;
        var inventory = placed.ToLookup(kind => kind);
        var paintings = stage.StartsWith(HOVER, StringComparison.Ordinal) ? ONE : inventory[PAINTING].Count();
        if (partner != null && (inventory[HAMMER].Count() < material || inventory[JUNK].Count() < material)
            || paintings == NONE && (stage.EndsWith(ZONE_B, StringComparison.Ordinal) || stage.StartsWith(SUB, StringComparison.Ordinal)))
            return null;

        return new((uint)paintings, (uint)material, (uint)material, goal.Rings, goal.Seconds, COMPLETION_ONLY.Contains(stage), partner);
    }

    internal static int? Count(Dictionary<string, FireIceStageResult> finishes, Func<string, FireIceLevelGoals?> goal,
        IEnumerable<(string Level, string? Kind)> items, IEnumerable<string> paintingLevels)
    {
        var found = items.ToLookup(item => item.Level, item => item.Kind);
        var paintings = paintingLevels.ToLookup(level => level);
        var goals = new Dictionary<string, FireIceLevelGoals>();
        var records = new Dictionary<string, FireIceLevelRecord>();
        var valid = finishes.All(pair =>
        {
            var result = pair.Value;
            if (result?.PaintingPods == null || result.MostRings < NONE || result.FastestTicks <= NONE || goal(pair.Key) is not {} limits)
                return false;

            goals.Add(pair.Key, limits);
            records.Add(pair.Key, new(true, (uint)paintings[pair.Key].Count(), (uint)found[pair.Key].Count(kind => kind == HAMMER),
                (uint)found[pair.Key].Count(kind => kind == JUNK), (uint)result.MostRings, result.FastestTicks / TICKS_PER_SECOND));
            return true;
        });
        return valid ? FireIceLevelGoals.CountPerfect(goals, records) : null;
    }
}
