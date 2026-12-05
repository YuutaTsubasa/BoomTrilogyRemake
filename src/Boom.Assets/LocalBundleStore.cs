namespace Boom.Remake.Assets;

public static class LocalBundleStore
{
    private const string STAGING_PREFIX = ".boom-import-", STAGING_SUFFIX = ".tmp", HEX_FORMAT = "N";
    private const int COPY_BUFFER = 64 * 1024;

    public static void Import(Stream source, string destinationPath)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        var fullPath = Path.GetFullPath(destinationPath);
        var directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrEmpty(directory))
            throw new ArgumentException("Destination path must include a directory.", nameof(destinationPath));

        Directory.CreateDirectory(directory);
        var staging = Path.Combine(directory, STAGING_PREFIX + Guid.NewGuid().ToString(HEX_FORMAT) + STAGING_SUFFIX);
        try
        {
            using (var output = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None, COPY_BUFFER))
            {
                source.CopyTo(output, COPY_BUFFER);
                output.Flush(flushToDisk: true);
            }

            using (var verified = new LocalBundleReader(staging))
                verified.Verify();
            File.Move(staging, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(staging))
                File.Delete(staging);
        }
    }
}
