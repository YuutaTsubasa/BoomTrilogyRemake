using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal static unsafe class FileDialog
{
    private const string START = "Do you want to start a new game?", DELETE = "Do you want to delete this Save Data?";
    private const string CONFIRM = "Remove this save from the file list?", YES = "Yes", NO = "No";
    private const float CENTER = MenuPainter.WIDTH * MenuPainter.HALF, TOP = 180, HEIGHT = 148, WIDTH = 520;
    private const float INSET = 27, TYPE = 25, CHOICE_Y = 268, CHOICE_X = 72, LINE = 3, CHOICE_WIDTH = 64;
    private const byte RED = 17, GREEN = 32, BLUE = 51, OPACITY = 246;
    private const byte GOLD_R = 255, GOLD_G = 206, GOLD_B = 80;

    public static void Draw(SDL_Renderer* renderer, MenuFont font, TrilogyMenu menu, string? message)
    {
        var prompt = menu.Question switch { FileQuestion.StartNew => START, FileQuestion.Delete => DELETE,
            FileQuestion.ConfirmDeletion => CONFIRM, _ => message };
        if (prompt is null)
            return;

        var rect = new SDL_FRect { x = CENTER - WIDTH * MenuPainter.HALF, y = TOP, w = WIDTH, h = HEIGHT };
        if (!SDL_SetRenderDrawColor(renderer, RED, GREEN, BLUE, OPACITY) || !SDL_RenderFillRect(renderer, &rect))
            throw new IOException(SDL_GetError());

        font.Draw(renderer, prompt, CENTER, TOP + INSET, TYPE);
        if (menu.Question == FileQuestion.None)
            return;

        font.Draw(renderer, YES, CENTER - CHOICE_X, CHOICE_Y, TYPE, menu.Yes);
        font.Draw(renderer, NO, CENTER + CHOICE_X, CHOICE_Y, TYPE, !menu.Yes);
        rect = new() { x = CENTER + (menu.Yes ? -CHOICE_X : CHOICE_X) - CHOICE_WIDTH * MenuPainter.HALF,
            y = CHOICE_Y + TYPE + LINE, w = CHOICE_WIDTH, h = LINE };
        if (!SDL_SetRenderDrawColor(renderer, GOLD_R, GOLD_G, GOLD_B, byte.MaxValue) || !SDL_RenderFillRect(renderer, &rect))
            throw new IOException(SDL_GetError());
    }
}
