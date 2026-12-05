namespace Boom.Remake.Player;

internal readonly record struct MenuControls(string Move, string Confirm, string Back, string Delete)
{
    public static readonly MenuControls KEYBOARD = new("Left / Right", "Enter", "Esc", "Y");
    public static readonly MenuControls GAMEPAD = new("D-pad", "A", "B", "Y");
    public static readonly MenuControls PLAY_STATION = new("D-pad", "Cross", "Circle", "Triangle");
}
