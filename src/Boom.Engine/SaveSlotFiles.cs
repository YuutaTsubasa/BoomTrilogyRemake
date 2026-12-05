using System.Collections.Immutable;
using System.Security.Cryptography;
using Boom.Remake.IO;

namespace Boom.Remake.Engine;

public sealed class SaveSlotFiles
{
    private const string LYRIC = "lyric", CRYSTAL = "crystal", FIRE_ICE = "fire-ice", EXTENSION = ".json";
    private const string SEPARATOR = "-", ARCHIVE_PREFIX = "removed-", COMPACT_GUID = "N";
    private const int FIRST = 0, LAST = 2, NUMBER_OFFSET = 1;
    public static ImmutableList<string> GameKeys { get; } = [LYRIC, CRYSTAL, FIRE_ICE];
    public string Path { get; }
    public string GameKey { get; }

    public SaveSlotFiles(string directory, string gameKey, int index)
    {
        if (gameKey is not (LYRIC or CRYSTAL or FIRE_ICE))
            throw new ArgumentOutOfRangeException(nameof(gameKey));

        ArgumentOutOfRangeException.ThrowIfLessThan(index, FIRST);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, LAST);
        var stem = index == FIRST ? gameKey : gameKey + SEPARATOR + (index + NUMBER_OFFSET);
        GameKey = gameKey;
        Path = System.IO.Path.Combine(System.IO.Path.GetFullPath(directory), stem + EXTENSION);
    }

    public bool Occupied => File.Exists(Path);

    public string? Fingerprint() => AtomicFile.Read(Path, _Fingerprint);

    public string? Archive(string expectedFingerprint)
    {
        ArgumentException.ThrowIfNullOrEmpty(expectedFingerprint);
        var backup = System.IO.Path.ChangeExtension(Path, ARCHIVE_PREFIX + Guid.NewGuid().ToString(COMPACT_GUID) + EXTENSION);
        return AtomicFile.MoveIf(Path, backup, stream => _Fingerprint(stream) == expectedFingerprint) ? backup : null;
    }

    private static string _Fingerprint(Stream stream) => Convert.ToHexString(SHA256.HashData(stream));
}
