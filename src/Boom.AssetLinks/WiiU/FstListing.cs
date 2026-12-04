namespace Boom.Remake.Assets.WiiU;

internal static class FstListing
{
    public const string COMMAND = "list-fst";
    public const string IMAGE = "list-wux";
    public const string READ = "read-wux";
    private const string SYSTEM = "SI";

    public static void Print(string path) => _Print(WudFileTable.Parse(File.ReadAllBytes(path)));

    public static void Game(string path, string discKeyFile, string commonKeyFile, string? entry = null)
    {
        using var image = new WuxStream(path);
        using var reader = WudKeyFile.Read(discKeyFile, discKey => WudKeyFile.Read(commonKeyFile,
            commonKey => WudGame.Open(image, discKey, commonKey)));
        if (entry == null)
        {
            _Print(reader.Table);
            return;
        }

        _Copy(reader, entry);
    }

    public static void PrintImage(string path, string discKeyFile, string name = SYSTEM, string? partitionKeyFile = null) =>
        _WithReader(path, discKeyFile, name, partitionKeyFile, reader => _Print(reader.Table));

    public static void Copy(string path, string discKeyFile, string entry, string name = SYSTEM, string? partitionKeyFile = null) =>
        _WithReader(path, discKeyFile, name, partitionKeyFile, reader => _Copy(reader, entry));

    private static void _Copy(WudFileReader reader, string entry)
    {
        using var output = Console.OpenStandardOutput();
        reader.CopyTo(entry, output);
    }

    private static void _WithReader(string path, string discKeyFile, string name, string? partitionKeyFile, Action<WudFileReader> use)
    {
        using var image = new WuxStream(path);
        using var reader = WudKeyFile.Read(discKeyFile, discKey =>
        {
            var partitions = WudPartition.Read(image, discKey);
            var partition = partitions.FirstOrDefault(item => item.Name == name)
                ?? throw new InvalidDataException($"Missing Wii U partition {name}.");
            var end = partition.End(partitions, image.Length);
            return partitionKeyFile == null ? new WudFileReader(image, partition, end, discKey)
                : WudKeyFile.Read(partitionKeyFile, key => new WudFileReader(image, partition, end, key));
        });
        use(reader);
    }

    private static void _Print(WudFileTable table)
    {
        Array.ForEach(table.Files.ToArray(), file => Console.WriteLine($"{file.Section}\t{file.Offset}\t{file.Length}\t{file.Path}"));
    }
}
