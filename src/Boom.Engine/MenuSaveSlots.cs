namespace Boom.Remake.Engine;

public sealed class MenuSaveSlots
{
    private const int FIRST = 0;
    private static readonly int[] SLOT_INDICES = Enumerable.Range(FIRST, TrilogyMenu.FILES).ToArray();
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
        _files = gameKeys.Select(key => Array.ConvertAll(SLOT_INDICES, index => new SaveSlotFiles(directory, key, index))).ToArray();
        if (_files.Length != TrilogyMenu.GAMES)
            throw new ArgumentException("Expected a save key for each game.", nameof(gameKeys));

        Occupied = Array.ConvertAll(_files, slots => Array.ConvertAll(slots, slot => slot.Occupied));
        Progress = Array.ConvertAll(_files, slots => slots.Select(_readProgress).ToArray());
    }

    public TrilogyMenu Apply(TrilogyMenu current, MenuInput input, bool available)
    {
        Message = null;
        var slot = _files[current.Game][current.Slot];
        var occupied = Occupied[current.Game][current.Slot];
        try
        {
            _FingerprintTheShownSaveBeforeRefresh(current, input, slot, occupied);
            var stale = _Stale(current, input);
            occupied = Occupied[current.Game][current.Slot];
            if (stale)
            {
                Message = CHANGED;
                return _Back(current, available, occupied);
            }

            var next = current.Apply(input, available, occupied);
            _Follow(current, next);
            return next.Page == MenuPage.RemoveFile ? _Remove(current, next, slot) : next;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Message = UNAVAILABLE;
            return _Back(current, available, occupied);
        }
    }

    private static TrilogyMenu _Back(TrilogyMenu current, bool available, bool occupied) =>
        current.Question == FileQuestion.None ? current : current.Apply(MenuInput.Back, available, occupied);

    private bool _Stale(TrilogyMenu current, MenuInput input)
    {
        if (current.Page != MenuPage.Slots || input is not (MenuInput.Confirm or MenuInput.Delete))
            return false;

        var changed = _Refresh(current.Game, current.Slot);
        return changed && (current.Question == FileQuestion.None || input == MenuInput.Confirm && current.Yes);
    }

    private void _Follow(TrilogyMenu current, TrilogyMenu next)
    {
        if (current.Page == MenuPage.Title && next.Page == MenuPage.Slots)
            Array.ForEach(SLOT_INDICES, index => _Refresh(next.Game, index));
        else if (next.Page == MenuPage.Slots && current.Slot != next.Slot)
            _Refresh(next.Game, next.Slot);
    }

    private void _FingerprintTheShownSaveBeforeRefresh(TrilogyMenu current, MenuInput input, SaveSlotFiles slot, bool occupied)
    {
        if (current.Page != MenuPage.Slots || input != MenuInput.Delete || current.Question != FileQuestion.None || !occupied)
            return;

        _fingerprint = slot.Fingerprint();
    }

    private TrilogyMenu _Remove(TrilogyMenu current, TrilogyMenu next, SaveSlotFiles slot)
    {
        if (_fingerprint is null || slot.Archive(_fingerprint) is null)
            Message = CHANGED;
        _Refresh(current.Game, current.Slot);
        return next.AfterRemoval();
    }

    private bool _Refresh(int game, int index)
    {
        var slot = _files[game][index];
        var occupied = slot.Occupied;
        var progress = occupied ? _readProgress(slot) : null;
        var changed = Occupied[game][index] != occupied || Progress[game][index] != progress;
        Occupied[game][index] = occupied;
        Progress[game][index] = progress;
        return changed;
    }
}
