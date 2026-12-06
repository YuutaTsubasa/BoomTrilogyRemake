using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

public readonly record struct CrystalCompletion(int Blueprints, int CrystalShards, int RingAndTimeTokens, int Badges, int Toys)
{
    private const int BLUEPRINTS = 48, SHARDS = 40, TOKENS = 36, BADGES = 34, TOYS = 61;
    private const float ITEMS = .15f, BADGE_WEIGHT = .45f, TOY_WEIGHT = .10f, EMPTY = 0f, FULL = 1f, PERCENT = 100f;
    [JsonIgnore] public int SequenceSteps => Toys;
    [JsonInclude, JsonPropertyName(nameof(SequenceSteps))] internal int LegacyToys { init => Toys = Math.Max(Toys, value); }

    public int Percent
    {
        get
        {
            var total = _Credit(Blueprints, BLUEPRINTS) * ITEMS + _Credit(CrystalShards, SHARDS) * ITEMS
                + _Credit(RingAndTimeTokens, TOKENS) * ITEMS + _Credit(Badges, BADGES) * BADGE_WEIGHT + _Credit(Toys, TOYS) * TOY_WEIGHT;
            return (int)(Math.Clamp(total, EMPTY, FULL) * PERCENT);
        }
    }

    private static float _Credit(int count, int maximum) => Math.Clamp(count * (FULL / maximum), EMPTY, FULL);
}

public readonly record struct FireIceCompletion(int Paintings, int Levels, int PerfectLevels, int Hammers, int Junk, int Mechs)
{
    internal const int LEVELS = 74;
    private const int PAINTINGS = 36, HAMMERS = 70, JUNK = 60, MECHS = 11;
    private const float PERCENT_TO_WEIGHT = .01f, STANDARD = 20 * PERCENT_TO_WEIGHT, PERFECT_AND_HAMMER = 10 * PERCENT_TO_WEIGHT;
    private const float EMPTY = 0f, FULL = 1f, PERCENT = 100f;
    private const float COMPLETION_TOLERANCE = .00001f;

    public int Percent
    {
        get
        {
            var total = Paintings * (FULL / PAINTINGS) * STANDARD + Levels * (FULL / LEVELS) * STANDARD
                + PerfectLevels * (FULL / LEVELS) * PERFECT_AND_HAMMER + Hammers * (FULL / HAMMERS) * PERFECT_AND_HAMMER
                + Junk * (FULL / JUNK) * STANDARD + Mechs * (FULL / MECHS) * STANDARD;
            var fraction = Math.Clamp(total, EMPTY, FULL);
            return (int)((FULL - fraction < COMPLETION_TOLERANCE ? FULL : fraction) * PERCENT);
        }
    }
}
