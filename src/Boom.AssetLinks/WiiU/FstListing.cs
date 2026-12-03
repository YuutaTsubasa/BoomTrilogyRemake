namespace Boom.Remake.Assets.WiiU;

internal static class FstListing
{
    public const string COMMAND = "list-fst";
    public const string IMAGE = "list-wux";
    private const string SYSTEM = "SI";

    public static void Print(string path) => _Print(WudFileTable.Parse(File.ReadAllBytes(path)));

    public static void PrintImage(string path, string discKeyFile, string name = SYSTEM, string? partitionKeyFile = null)
    {
        using var image = new WuxStream(path);
        var table = WudKeyFile.Read(discKeyFile, discKey =>
        {
            var partitions = WudPartition.Read(image, discKey);
            var partition = partitions.FirstOrDefault(item => item.Name == name)
                ?? throw new InvalidDataException($"Missing Wii U partition {name}.");
            var end = partitions.Where(item => item.Offset > partition.Offset)
                .Select(item => item.Offset).DefaultIfEmpty(image.Length).Min();
            return partitionKeyFile == null ? partition.ReadFileTable(image, end, discKey)
                : WudKeyFile.Read(partitionKeyFile, key => partition.ReadFileTable(image, end, key));
        });
        _Print(table);
    }

    private static void _Print(WudFileTable table)
    {
        Array.ForEach(table.Files.ToArray(), file => Console.WriteLine($"{file.Section}\t{file.Offset}\t{file.Length}\t{file.Path}"));
    }
}
