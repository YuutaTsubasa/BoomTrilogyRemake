using System.Text;
using System.Text.Json;
using System.Text.Unicode;

namespace Boom.Remake.Assets;

internal static class ConvertedJson
{
    private static readonly string FORMAT = RecipeEnum<AssetFormat>.Name(AssetFormat.Json);

    public static bool Matches(string id, string format) => format == FORMAT && AssetLink.IsReserved(id);

    internal static ReadOnlySpan<byte> Payload(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith(Encoding.UTF8.Preamble) ? bytes[Encoding.UTF8.Preamble.Length..] : bytes;

    public static void Validate(string id, ReadOnlySpan<byte> bytes)
    {
        if (!Utf8.IsValid(bytes))
            throw new InvalidDataException($"Invalid JSON {id}: expected UTF-8.");

        try
        {
            var reader = new Utf8JsonReader(Payload(bytes));
            if (!reader.Read())
                throw new JsonException("Expected a JSON value.");

            reader.Skip();
            if (reader.Read())
                throw new JsonException("Expected the end of the document.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"Invalid JSON {id}: {error.Message}", error);
        }
    }
}
