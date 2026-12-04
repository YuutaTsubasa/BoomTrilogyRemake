namespace Boom.Remake.Assets.WiiU;

internal static class FstListing
{
    public const string COMMAND = "list-fst";

    public static void Print(string path)
    {
        var table = WudFileTable.Parse(File.ReadAllBytes(path));
        Array.ForEach(table.Files.ToArray(), file => Console.WriteLine($"{file.Section}\t{file.Offset}\t{file.Length}\t{file.Path}"));
    }
}
