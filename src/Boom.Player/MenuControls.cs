using Boom.Remake.Engine;

namespace Boom.Remake.Player;

internal readonly record struct MenuControls(string Move, string Confirm, string Back, string Delete)
{
    public static readonly MenuControls KEYBOARD = new("Left / Right", "Enter", "Esc", "Y");
    public static readonly MenuControls GAMEPAD = new("D-pad", "A", "B", "Y");
    public static readonly MenuControls PLAY_STATION = new("D-pad", "Cross", "Circle", "Triangle");
    private const string LIBRARY = "{0}   Choose game      {1}   Select      {2}   Exit", TITLE = "{1}   Start      {2}   Back";
    private const string QUESTION = "{0}   Choose      {1}   Confirm      {2}   Cancel", EMPTY = "{0}   Choose file      {1}   Select      {2}   Back";
    private const string USED = "{0}   Choose file      {1}   Continue      {3}   Delete      {2}   Back";

    public string Legend(TrilogyMenu menu, bool occupied) => string.Format(menu.Page switch
    {
        MenuPage.Library => LIBRARY, MenuPage.Title => TITLE, _ when menu.Question != FileQuestion.None => QUESTION,
        _ when occupied => USED, _ => EMPTY
    }, Move, Confirm, Back, Delete);
}
