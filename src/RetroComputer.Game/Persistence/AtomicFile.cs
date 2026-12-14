namespace RetroComputer.Game.Persistence;

/// <summary>
/// Writes a file so that an interrupted write never leaves it unreadable: the new contents go to
/// <c>&lt;file&gt;.tmp</c>, flushed to the disk, which then takes the file's place, the previous file kept as
/// <c>&lt;file&gt;.bak</c>.
/// </summary>
public static class AtomicFile
{
    /// <summary>The suffix of the file being written.</summary>
    public const string TemporarySuffix = ".tmp";

    /// <summary>The suffix of the previous file, kept.</summary>
    public const string BackupSuffix = ".bak";

    /// <summary>Writes <paramref name="contents"/> as the file at <paramref name="path"/>.</summary>
    public static void Write(string path, ReadOnlyMemory<byte> contents) =>
        Write(path, stream => stream.Write(contents.Span));

    /// <summary>
    /// Writes the file at <paramref name="path"/> with what <paramref name="write"/> puts in the stream. If it
    /// throws, the file is left as it was.
    /// </summary>
    public static void Write(string path, Action<Stream> write)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(write);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);

        var temporary = path + TemporarySuffix;
        try
        {
            using var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None);
            write(stream);
            stream.Flush(flushToDisk: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }

        if (File.Exists(path))
            File.Replace(temporary, path, path + BackupSuffix, ignoreMetadataErrors: true);
        else
            File.Move(temporary, path);
    }
}
