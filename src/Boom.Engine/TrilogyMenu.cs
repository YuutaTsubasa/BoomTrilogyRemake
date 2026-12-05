using System.Collections.Immutable;

namespace Boom.Remake.Engine;

public enum MenuPage { Library, Title, Slots, Play, Closed, RemoveFile }
public enum FileQuestion { None, StartNew, Delete, ConfirmDeletion }

public readonly record struct TrilogyMenu
{
    private readonly record struct SlotPrompt(FileQuestion Question, bool Yes = false);
    private union MenuLocation(MenuPage, SlotPrompt);

    public const int GAMES = 3, FILES = 3;
    private const int FIRST = 0, NEXT = 1;
    private MenuLocation? Location { get; init; }
    public int Game { get; private init; }
    public MenuPage Page => Location switch { MenuPage page => page, SlotPrompt => MenuPage.Slots, null => MenuPage.Library };
    public FileQuestion Question => Location is SlotPrompt prompt ? prompt.Question : FileQuestion.None;
    public bool Yes => Location is SlotPrompt { Yes: true };
    private static readonly ImmutableArray<int> INITIAL_SLOTS = [FIRST, FIRST, FIRST];
    public ImmutableArray<int> Slots { get => field.IsDefault ? INITIAL_SLOTS : field; private init; }
    public int Slot => Slots[Game];

    public bool Equals(TrilogyMenu other) => Game == other.Game && Page == other.Page && Question == other.Question && Yes == other.Yes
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
        Location = page;
    }

    public TrilogyMenu Apply(MenuInput input, bool available) => Apply(input, available, occupied: true);

    public TrilogyMenu Apply(MenuInput input, bool available, bool occupied) => Location switch
    {
        SlotPrompt prompt => _Answer(prompt, input, available, occupied),
        MenuPage page => _Navigate(page, input, available, occupied),
        null => _Navigate(MenuPage.Library, input, available, occupied)
    };

    private TrilogyMenu _Navigate(MenuPage page, MenuInput input, bool available, bool occupied) =>
        (page, input) switch
        {
            (MenuPage.Play or MenuPage.Closed or MenuPage.RemoveFile, _) => this,
            (_, MenuInput.Close) or (MenuPage.Library, MenuInput.Back) => this with { Location = MenuPage.Closed },
            (MenuPage.Slots, MenuInput.Back) => this with { Location = MenuPage.Title },
            (MenuPage.Title, MenuInput.Back) => this with { Location = MenuPage.Library },
            (MenuPage.Library, MenuInput.Confirm) when available => this with { Location = MenuPage.Title },
            (MenuPage.Title, MenuInput.Confirm) when available => this with { Location = MenuPage.Slots },
            (MenuPage.Slots, MenuInput.Confirm) when available => this with { Location = occupied ? MenuPage.Play : new SlotPrompt(FileQuestion.StartNew) },
            (MenuPage.Slots, MenuInput.Delete) when occupied => this with { Location = new SlotPrompt(FileQuestion.Delete) },
            (MenuPage.Library, MenuInput.Previous or MenuInput.Next) => this with { Game = Move(Game, GAMES, input == MenuInput.Next) },
            (MenuPage.Slots, MenuInput.Previous or MenuInput.Next) => this with { Slots = Slots.SetItem(Game, Move(Slot, FILES, input == MenuInput.Next)) },
            _ => this
        };

    public TrilogyMenu AfterRemoval() => Page == MenuPage.RemoveFile ? this with { Location = MenuPage.Slots }
        : throw new InvalidOperationException("No save removal was confirmed.");

    private TrilogyMenu _Answer(SlotPrompt prompt, MenuInput input, bool available, bool occupied) => input switch
    {
        MenuInput.Close => this with { Location = MenuPage.Closed },
        MenuInput.Previous or MenuInput.Next => this with { Location = prompt with { Yes = !prompt.Yes } },
        MenuInput.Confirm when prompt is { Yes: true, Question: FileQuestion.StartNew } && available && !occupied
            => this with { Location = MenuPage.Play },
        MenuInput.Confirm when prompt is { Yes: true, Question: FileQuestion.Delete } && occupied
            => this with { Location = new SlotPrompt(FileQuestion.ConfirmDeletion) },
        MenuInput.Confirm when prompt is { Yes: true, Question: FileQuestion.ConfirmDeletion } && occupied
            => this with { Location = MenuPage.RemoveFile },
        MenuInput.Confirm or MenuInput.Back => this with { Location = MenuPage.Slots },
        _ => this
    };

    internal static int Move(int index, int count, bool next) => (index + (next ? NEXT : count - NEXT)) % count;

    public float PanelShare(int panel)
    {
        const float FOCUSED = .42f, UNFOCUSED = .29f, FULL = 1f, HIDDEN = 0f;
        ArgumentOutOfRangeException.ThrowIfNegative(panel);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(panel, GAMES);
        return Page == MenuPage.Library
            ? panel == Game
                ? FOCUSED
                : UNFOCUSED
            : panel == Game
                ? FULL
                : HIDDEN;
    }
}
