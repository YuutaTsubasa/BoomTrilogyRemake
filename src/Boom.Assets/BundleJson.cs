using System.Text;

namespace Boom.Remake.Assets;

public static class BundleJson
{
    public static ReadOnlySpan<byte> Payload(ReadOnlySpan<byte> bytes)
    {
        var preamble = Encoding.UTF8.Preamble;
        return bytes.StartsWith(preamble) ? bytes[preamble.Length..] : bytes;
    }
}
