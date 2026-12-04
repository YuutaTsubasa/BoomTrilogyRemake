using System.Collections.Immutable;

namespace Boom.Remake.Engine;

public enum MenuPage { Library, Title, Slots, Play, Closed, RemoveFile }
public enum MenuInput { Previous, Next, Confirm, Back, Close, Delete }
public enum FileQuestion { None, StartNew, Delete, ConfirmDeletion }

public sealed record TrilogyMenu
{
    public const int GAMES = 3, FILES = 3;
    private const int FIRST = 0, NEXT = 1;
    public int Game { get; private init; }
    public MenuPage Page { get; private init; }
    public FileQuestion Question { get; private init; }
    public bool Yes { get; private init; }
    public ImmutableArray<int> Slots { get; private init; }
    public int Slot => Slots[Game];

    public bool Equals(TrilogyMenu? other) => ReferenceEquals(this, other) || other is not null
        && Game == other.Game && Page == other.Page && Question == other.Question && Yes == other.Yes
        && Slots.AsSpan().SequenceEqual(other.Slots.AsSpan());

    public override int GetHashCode() => Slots.Aggregate(HashCode.Combine(Game, Page, Question, Yes), (hash, slot) => HashCode.Combine(hash, slot));

    public TrilogyMenu(int game, IEnumerable<int> slots, MenuPage page = MenuPage.Library)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(game);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(game, GAMES);
        if (page is not (MenuPage.Library or MenuPage.Title or MenuPage.Slots))
            throw new ArgumentOutOfRangeException(nameof(page));

        Slots = slots.ToImmutableArray();
        if (Slots.Length != GAMES || Slots.Any(index => index is < FIRST or >= FILES))
            throw new ArgumentException("Expected a valid file index for each game.", nameof(slots));

        Game = game;
        Page = page;
    }

    public TrilogyMenu Apply(MenuInput input, bool available) => Apply(input, available, occupied: true);

    public TrilogyMenu Apply(MenuInput input, bool available, bool occupied)
    {
        if (Page is MenuPage.Play or MenuPage.Closed or MenuPage.RemoveFile)
            return this;

        if (Question != FileQuestion.None)
            return _Answer(input, available, occupied);

        return (Page, input) switch
        {
            (_, MenuInput.Close) or (MenuPage.Library, MenuInput.Back) => this with { Page = MenuPage.Closed },
            (MenuPage.Slots, MenuInput.Back) => this with { Page = MenuPage.Title },
            (MenuPage.Title, MenuInput.Back) => this with { Page = MenuPage.Library },
            (MenuPage.Library, MenuInput.Confirm) when available => this with { Page = MenuPage.Title },
            (MenuPage.Title, MenuInput.Confirm) when available => this with { Page = MenuPage.Slots },
            (MenuPage.Slots, MenuInput.Confirm) when available => occupied ? this with { Page = MenuPage.Play } : this with { Question = FileQuestion.StartNew },
            (MenuPage.Slots, MenuInput.Delete) when occupied => this with { Question = FileQuestion.Delete },
            (MenuPage.Library, MenuInput.Previous or MenuInput.Next) => this with { Game = Move(Game, GAMES, input == MenuInput.Next) },
            (MenuPage.Slots, MenuInput.Previous or MenuInput.Next) => this with { Slots = Slots.SetItem(Game, Move(Slot, FILES, input == MenuInput.Next)) },
            _ => this
        };

    }

    public TrilogyMenu AfterRemoval() => Page == MenuPage.RemoveFile ? this with { Page = MenuPage.Slots }
        : throw new InvalidOperationException("No save removal was confirmed.");

    private TrilogyMenu _Answer(MenuInput input, bool available, bool occupied) => input switch
    {
        MenuInput.Close => this with { Page = MenuPage.Closed, Question = FileQuestion.None, Yes = false },
        MenuInput.Previous or MenuInput.Next => this with { Yes = !Yes },
        MenuInput.Confirm when Yes && Question == FileQuestion.StartNew && available && !occupied
            => this with { Page = MenuPage.Play, Question = FileQuestion.None, Yes = false },
        MenuInput.Confirm when Yes && Question == FileQuestion.Delete && occupied
            => this with { Question = FileQuestion.ConfirmDeletion, Yes = false },
        MenuInput.Confirm when Yes && Question == FileQuestion.ConfirmDeletion && occupied
            => this with { Page = MenuPage.RemoveFile, Question = FileQuestion.None, Yes = false },
        MenuInput.Confirm or MenuInput.Back => this with { Question = FileQuestion.None, Yes = false },
        _ => this
    };

    internal static int Move(int index, int count, bool next) => (index + (next ? NEXT : count - NEXT)) % count;

    public float PanelShare(int panel)
    {
        const float FOCUSED = .42f, UNFOCUSED = .29f, FULL = 1f, HIDDEN = 0f;
        ArgumentOutOfRangeException.ThrowIfNegative(panel);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(panel, GAMES);
        return Page == MenuPage.Library
            ? (panel == Game
                ? FOCUSED
                : UNFOCUSED)
            : (panel == Game
                ? FULL
                : HIDDEN);
    }
}
