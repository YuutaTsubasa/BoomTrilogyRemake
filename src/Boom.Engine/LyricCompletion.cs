namespace Boom.Remake.Engine;

public readonly record struct LyricCompletion(uint PartChests, uint Shinies, uint Crowns, uint Rings, uint ChoiceUpgrades,
    uint TeamUpgradeLevels, uint LastObjective)
{
    private const uint PART_CHESTS = 176, SHINIES = 68, CROWNS = 198, RINGS = 25000, CHOICES = 9, TEAM_LEVELS = 16;
    private const uint OBJECTIVES = 48;
    private const int FIRST = 0, MIN_NONZERO = 1, PERCENT = 100;
    private const float GROUPS = 6f, COLLECTION_WEIGHT = .6f, OBJECTIVE_WEIGHT = .4f, FULL = 1f;
    private const double NONZERO_BONUS = .001;

    public int Percent
    {
        get
        {
            var value = Fraction * PERCENT;
            return value > FIRST ? Math.Max(MIN_NONZERO, (int)value) : FIRST;
        }
    }

    public float Fraction
    {
        get
        {
            var total = _Ratio(PartChests, PART_CHESTS) + _Ratio(Shinies, SHINIES) + _Ratio(Crowns, CROWNS)
                + _Ratio(Rings, RINGS) + _Ratio(ChoiceUpgrades, CHOICES) + _Ratio(TeamUpgradeLevels, TEAM_LEVELS);
            var story = _Ratio(LastObjective, OBJECTIVES);
            var value = MathF.FusedMultiplyAdd(story, OBJECTIVE_WEIGHT, total / GROUPS * COLLECTION_WEIGHT);
            return value == FIRST ? value : Math.Clamp((float)(value + NONZERO_BONUS), FIRST, FULL);
        }
    }

    private static float _Ratio(uint current, uint maximum) => (float)Math.Min(current, maximum) / maximum;
}
