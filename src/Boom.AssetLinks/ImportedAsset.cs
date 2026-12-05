namespace Boom.Remake.Assets;

internal static class ImportedAsset
{
    private const char EXTENSION = '.';

    public static void Write(string directory, AssetLink link, Action<Stream> write, params string[] inputs)
    {
        var destination = Path.GetFullPath(Path.Combine(directory, link.Id + EXTENSION + RecipeEnum<AssetFormat>.Name(link.Format)));
        if (inputs.Any(input => destination.Equals(Path.GetFullPath(input), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Asset destination must differ from the input files.");

        _Write(destination, write);
        Console.WriteLine($"{link.Id} -> {destination}");
    }

    private static void _Write(string destination, Action<Stream> write)
    {
        var directory = Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = Path.Combine(directory.FullName, Path.GetRandomFileName());
        var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file)
                write(file);
            File.Move(temporary, destination, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }
}
