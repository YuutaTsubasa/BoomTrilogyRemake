using Boom.Remake.Engine;

namespace Boom.Remake.Player;

internal sealed class MenuSaveSlots
{
    private const int FIRST = 0;
    private const string CHANGED = "Save data changed. Select the file again.", UNAVAILABLE = "Could not access this save file.";
    private readonly SaveSlotFiles[][] _files;
    private string? _fingerprint;
    public bool[][] Occupied { get; }
    public string? Message { get; private set; }

    public MenuSaveSlots(string directory)
    {
        _files = Array.ConvertAll(MenuGame.ALL, game => Enumerable.Range(FIRST, TrilogyMenu.FILES)
            .Select(index => new SaveSlotFiles(directory, game.SaveKey, index)).ToArray());
        Occupied = Array.ConvertAll(_files, slots => Array.ConvertAll(slots, slot => slot.Occupied));
    }

    public TrilogyMenu Apply(TrilogyMenu current, MenuInput input, bool available)
    {
        Message = null;
        var slot = _files[current.Game][current.Slot];
        var occupied = slot.Occupied;
        Occupied[current.Game][current.Slot] = occupied;
        var next = current.Apply(input, available, occupied);
        try
        {
            if (current.Question == FileQuestion.None && next.Question == FileQuestion.Delete)
                _fingerprint = slot.Fingerprint();
            if (next.Page == MenuPage.RemoveFile)
            {
                if (_fingerprint is null || slot.Archive(_fingerprint) is null)
                    Message = CHANGED;
                Occupied[current.Game][current.Slot] = slot.Occupied;
                return next.AfterRemoval();
            }

            return next;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Message = UNAVAILABLE;
            return current.Question == FileQuestion.None ? current : current.Apply(MenuInput.Back, available, occupied);
        }
    }
}
