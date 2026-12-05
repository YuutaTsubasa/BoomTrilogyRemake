namespace Boom.Remake.IO;

internal static class AtomicFile
{
    internal readonly ref struct Publication
    {
        private static readonly Mutex MUTEX = new(false, "BoomTrilogy.AtomicFile.Publish",
            new NamedWaitHandleOptions { CurrentUserOnly = true, CurrentSessionOnly = false });

        public static Publication Acquire()
        {
            try { MUTEX.WaitOne(); }
            catch (AbandonedMutexException) { }

            return default;
        }

        public void Dispose() => MUTEX.ReleaseMutex();
    }

    private const FileShare READERS_AND_REPLACEMENT = FileShare.Read + (int)FileShare.Delete;
    private const int MAX_SNAPSHOT_BYTES = 1024 * 1024;

    public static T? Read<T>(string path, Func<Stream, T> read) where T : class
    {
        byte[] bytes;
        using (Publication.Acquire())
        {
            using var file = _Open(path);
            if (file is null)
                return null;

            var length = file.Length;
            if (length > MAX_SNAPSHOT_BYTES)
                return read(file);

            bytes = new byte[(int)length];
            file.ReadExactly(bytes);
        }

        using var snapshot = new MemoryStream(bytes, writable: false);
        return read(snapshot);
    }

    public static void Write(string path, Action<FileStream> write)
    {
        var destination = Path.GetFullPath(path);
        var parent = Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = Path.Combine(parent.FullName, Path.GetRandomFileName());
        var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file)
                write(file);
            using var publication = Publication.Acquire();
            File.Move(temporary, destination, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    public static bool MoveIf(string path, string destination, Func<Stream, bool> matches)
    {
        using var publication = Publication.Acquire();
        using var stream = _Open(path);
        if (stream is null || !matches(stream))
            return false;

        File.Move(path, destination);
        return true;
    }

    private static FileStream? _Open(string path)
    {
        try { return File.Open(path, FileMode.Open, FileAccess.Read, READERS_AND_REPLACEMENT); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }
}
