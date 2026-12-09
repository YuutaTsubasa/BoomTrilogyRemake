using Boom.Remake.Engine;

namespace Boom.Remake.Player;

internal enum MenuPlayEnd { Leave, ReturnToFiles }

internal static class MenuPlayFlow
{
    private const int FIRST = 0, NEXT = 1;

    public static void Run(Func<TrilogyMenu?, TrilogyMenu> select, Func<TrilogyMenu, MenuPlayEnd> play)
    {
        TrilogyMenu? resume = null;
        Enumerable.InfiniteSequence(FIRST, NEXT).First(_ =>
        {
            var selected = select(resume);
            if (selected.Page != MenuPage.Play || play(selected) != MenuPlayEnd.ReturnToFiles)
                return true;

            resume = new(selected.Game, selected.Slots, MenuPage.Slots);
            return false;
        });
    }
}
