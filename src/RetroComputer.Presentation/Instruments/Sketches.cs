using RetroComputer.Game.Mods;

namespace RetroComputer.Presentation.Instruments;

/// <summary>
/// The text of each sketch the mods supply, one file per sketch, <c>&lt;mod&gt;/sketches/&lt;sketch-id&gt;.ino</c>,
/// named by the sketch's full id (<c>core/sketches/core.bus-monitor.ino</c>). Read once, in the mods' load order: the
/// last mod loaded wins a file for the same sketch. In the first milestone a sketch is fixed: its face shows it, read
/// only.
/// </summary>
public sealed class Sketches
{
    /// <summary>The folder of a mod's sketches.</summary>
    public const string Folder = "sketches";

    /// <summary>The extension of a sketch's file.</summary>
    public const string Extension = ".ino";

    private readonly Dictionary<string, string> _texts = new(StringComparer.Ordinal);

    /// <summary>No sketch at all.</summary>
    public static Sketches None { get; } = new();

    /// <summary>The ids of the sketches found, in order.</summary>
    public IReadOnlyList<string> Ids => [.. _texts.Keys.Order(StringComparer.Ordinal)];

    /// <summary>Reads the sketches of the mods loaded, in their load order.</summary>
    public static Sketches Load(LoadedMods mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        return Load(mods.Mods.Select(mod => mod.Folder));
    }

    /// <summary>Reads the sketches of the mods in <paramref name="modFolders"/>, in that order.</summary>
    public static Sketches Load(IEnumerable<string> modFolders)
    {
        ArgumentNullException.ThrowIfNull(modFolders);
        var sketches = new Sketches();
        foreach (var modFolder in modFolders)
        {
            var folder = Path.Combine(modFolder, Folder);
            if (!Directory.Exists(folder))
                continue;
            foreach (var file in Directory.EnumerateFiles(folder, "*" + Extension).Order(StringComparer.Ordinal))
                sketches._texts[Path.GetFileNameWithoutExtension(file)] = File.ReadAllText(file).ReplaceLineEndings("\n");
        }

        return sketches;
    }

    /// <summary>The text of sketch <paramref name="id"/>, or <see langword="null"/> if no mod supplies it.</summary>
    public string? Text(string id) => _texts.GetValueOrDefault(id);
}
