using Boom.Remake.Engine;

namespace Boom.Remake.Player;

internal readonly record struct MenuHint(string Key, string Action);

internal readonly record struct MenuControls(string Move, string Confirm, string Back, string Delete)
{
    public static readonly MenuControls KEYBOARD = new("Left / Right", "Enter", "Esc", "Y");
    public static readonly MenuControls GAMEPAD = new("D-pad", "A", "B", "Y");
    public static readonly MenuControls PLAY_STATION = new("D-pad", "Cross", "Circle", "Triangle");
    private const string CHOOSE = "Choose", CHOOSE_GAME = "Choose game", CHOOSE_FILE = "Choose file", SELECT = "Select", EXIT = "Exit";
    private const string START = "Start", BACK = "Back", CONFIRM = "Confirm", CANCEL = "Cancel", PLAY = "Play", CONTINUE = "Continue", DELETE = "Delete";

    public MenuHint[] Legend(TrilogyMenu menu, bool occupied) => menu.Page switch
    {
        MenuPage.Library => [new(Move, CHOOSE_GAME), new(Confirm, SELECT), new(Back, EXIT)],
        MenuPage.Title => [new(Confirm, START), new(Back, BACK)],
        _ when menu.Question != FileQuestion.None => [new(Move, CHOOSE), new(Confirm, CONFIRM), new(Back, CANCEL)],
        _ when occupied => [new(Move, CHOOSE_FILE), new(Confirm, CONTINUE), new(Delete, DELETE), new(Back, BACK)],
        _ => [new(Move, CHOOSE_FILE), new(Confirm, PLAY), new(Back, BACK)]
    };
}
