namespace RetroComputer.Presentation.Tests;

/// <summary>A folder under the system's temporary folder, deleted with its content on dispose.</summary>
internal sealed class TemporaryFolder : IDisposable
{
    public string Path { get; } =
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public TemporaryFolder() => Directory.CreateDirectory(Path);

    /// <summary>Writes <paramref name="content"/> at <paramref name="relativePath"/> and returns the full path, with the system's separators.</summary>
    public string Write(string relativePath, string content)
    {
        var path = System.IO.Path.GetFullPath(relativePath, Path);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
