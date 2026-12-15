namespace RetroComputer.Mods.Core.Tests.Assembler;

/// <summary>
/// The test programs beside this file, in <c>Programs/</c>: each source with the binary vasm made of it,
/// committed with the command that regenerates them (<c>Programs/regenerate.sh</c>).
/// </summary>
internal static class Programs
{
    public static string Folder { get; } = Path.Combine(RepositoryRoot(), "tests", "RetroComputer.Mods.Core.Tests", "Assembler", "Programs");

    /// <summary>The sources, by their path under <see cref="Folder"/>.</summary>
    public static IEnumerable<string> Sources() =>
        Directory.EnumerateFiles(Folder, "*.s", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Folder, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal);

    public static string Source(string name) => File.ReadAllText(Path.Combine(Folder, name));

    public static byte[] Expected(string name) => File.ReadAllBytes(Path.Combine(Folder, Path.ChangeExtension(name, ".bin")));

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "RetroComputer.slnx")))
                return folder.FullName;
        }

        throw new DirectoryNotFoundException($"RetroComputer.slnx not found above {AppContext.BaseDirectory}.");
    }
}
