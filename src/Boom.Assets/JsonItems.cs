using System.Text.Json;

namespace Boom.Remake.Assets;

public static class JsonItems
{
    public static JsonElement[] Items(this JsonElement array)
    {
        using var items = array.EnumerateArray();
        return items.ToArray();
    }
}
