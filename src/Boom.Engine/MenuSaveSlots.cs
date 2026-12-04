namespace Boom.Remake.Engine;

public sealed class MenuSaveSlots
{
    private const int FIRST = 0;
    private const string CHANGED = "Save data changed. Select the file again.", UNAVAILABLE = "Could not access this save file.";
    private readonly SaveSlotFiles[][] _files;
    private readonly Func<SaveSlotFiles, SaveCardProgress?> _readProgress;
    private string? _fingerprint;
    public bool[][] Occupied { get; }
    public SaveCardProgress?[][] Progress { get; }
    public string? Message { get; private set; }

    public MenuSaveSlots(string directory, IEnumerable<string> gameKeys, Func<SaveSlotFiles, SaveCardProgress?>? readProgress = null)
    {
        _readProgress = readProgress ?? SaveCardProgress.Read;
        _files = gameKeys.Select(key => Enumerable.Range(FIRST, TrilogyMenu.FILES)
            .Select(index => new SaveSlotFiles(directory, key, index)).ToArray()).ToArray();
        if (_files.Length != TrilogyMenu.GAMES)
            throw new ArgumentException("Expected a save key for each game.", nameof(gameKeys));

        Occupied = Array.ConvertAll(_files, slots => Array.ConvertAll(slots, slot => slot.Occupied));
        Progress = Array.ConvertAll(_files, slots => slots.Select(_readProgress).ToArray());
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
                Progress[current.Game][current.Slot] = _readProgress(slot);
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
