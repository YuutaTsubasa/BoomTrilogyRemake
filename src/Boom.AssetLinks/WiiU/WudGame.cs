using System.Security.Cryptography;

namespace Boom.Remake.Assets.WiiU;

public static class WudGame
{
    private const string SYSTEM = "SI", GAME = "GM00050000", TICKET = "/title.tik";
    private const string GAME_PARTITION = "game partition", SYSTEM_PARTITION = "SI partition", GAME_TICKET = "ticket for the game title";
    private const int PREFIX = 2, TITLE_ID = 0x1dc, ID_BYTES = 8, WRAPPED_KEY = 0x1bf, KEY_BYTES = 16;
    private const int MIN_TICKET = TITLE_ID + ID_BYTES, MAX_TICKET = 1024 * 1024, SINGLE = 1;

    internal static void WithFiles(string path, string discKeyFile, string commonKeyFile, Action<WudFileReader> use)
    {
        using var image = new WuxStream(path);
        using var reader = WudKeyFile.Read(discKeyFile, discKey => WudKeyFile.Read(commonKeyFile,
            commonKey => Open(image, discKey, commonKey)));
        use(reader);
    }

    public static WudFileReader Open(Stream image, ReadOnlySpan<byte> discKey, ReadOnlySpan<byte> commonKey)
    {
        if (commonKey.Length != KEY_BYTES)
            throw new ArgumentException("Expected a 16-byte Wii U common key.", nameof(commonKey));

        var partitions = WudPartition.Read(image, discKey);
        var game = _Single(partitions.Where(part => part.Name.StartsWith(GAME, StringComparison.Ordinal)), GAME_PARTITION);
        var system = _Single(partitions.Where(part => part.Name == SYSTEM), SYSTEM_PARTITION);
        using var metadata = new WudFileReader(image, system, system.End(partitions, image.Length), discKey);
        var matches = metadata.Table.Files.Where(file => file.Path.EndsWith(TICKET, StringComparison.Ordinal))
            .Select(file => _ReadTicket(metadata, file))
            .Where(ticket => game.Name.AsSpan(PREFIX).StartsWith(Convert.ToHexString(ticket.AsSpan(TITLE_ID, ID_BYTES)), StringComparison.OrdinalIgnoreCase));
        var matched = _Single(matches, GAME_TICKET);
        using var aes = Aes.Create();
        aes.SetKey(commonKey);
        var iv = new byte[KEY_BYTES];
        matched.AsSpan(TITLE_ID, ID_BYTES).CopyTo(iv);
        var titleKey = aes.DecryptCbc(matched.AsSpan(WRAPPED_KEY, KEY_BYTES), iv, PaddingMode.None);
        try { return new WudFileReader(image, game, game.End(partitions, image.Length), titleKey); }
        finally { CryptographicOperations.ZeroMemory(titleKey); }
    }

    private static byte[] _ReadTicket(WudFileReader reader, WudFile file)
    {
        if (file.Length is < MIN_TICKET or > MAX_TICKET)
            throw new InvalidDataException($"Invalid ticket size in {file.Path}.");

        using var buffer = new MemoryStream((int)file.Length);
        reader.CopyTo(file.Path, buffer);
        return buffer.GetBuffer();
    }

    private static T _Single<T>(IEnumerable<T> candidates, string what)
    {
        const int AMBIGUOUS = 2;
        var found = candidates.Take(AMBIGUOUS).ToArray();
        if (found.Length != SINGLE)
            throw new InvalidDataException($"Expected one {what} in the Wii U image.");

        return found.Single();
    }
}
