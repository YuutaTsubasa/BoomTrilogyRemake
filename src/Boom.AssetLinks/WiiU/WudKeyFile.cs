using System.Security.Cryptography;

namespace Boom.Remake.Assets.WiiU;

internal static class WudKeyFile
{
    private const int KEY_BYTES = 16;

    public static T Read<T>(string path, Func<byte[], T> use)
    {
        using var file = File.OpenRead(path);
        if (file.Length != KEY_BYTES)
            throw new InvalidDataException("Expected a 16-byte Wii U key file.");

        var key = new byte[KEY_BYTES];
        try
        {
            file.ReadExactly(key);
            return use(key);
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
}
