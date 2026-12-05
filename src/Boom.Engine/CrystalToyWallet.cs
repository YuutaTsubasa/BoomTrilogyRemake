using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

public readonly record struct CrystalToyWallet(int Tokens, int RegularToys, bool SpecialToy)
{
    public const int REGULAR_TOYS = 60;
    private const int EMPTY = 0, TOKEN = 1, CAPACITY = 60;
    public static CrystalToyWallet Empty { get; } = new(EMPTY, EMPTY, false);
    [JsonIgnore] public int CompletionCount => RegularToys == EMPTY ? EMPTY : Math.Clamp(RegularToys, EMPTY, REGULAR_TOYS) + (SpecialToy ? TOKEN : EMPTY);
    [JsonIgnore] public bool CanBuy => Tokens > EMPTY && RegularToys is >= EMPTY and < REGULAR_TOYS;

    public CrystalToyWallet Earn(int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        return this with { Tokens = (int)Math.Clamp((long)Tokens + amount, EMPTY, CAPACITY) };
    }

    public CrystalToyWallet Buy() => CanBuy ? this with { Tokens = Tokens - TOKEN, RegularToys = RegularToys + TOKEN } : this;
}
