namespace RetroComputer.Game.Mods;

/// <summary>A mod's file could not be loaded: it is invalid, or it breaks the tech tree. The message starts with the file.</summary>
public sealed class ModLoadException : Exception
{
    /// <param name="file">The file at fault.</param>
    /// <param name="reason">What is wrong with it.</param>
    /// <param name="inner">What was thrown reading it, if anything.</param>
    public ModLoadException(string file, string reason, Exception? inner = null)
        : base($"{file}: {reason}", inner)
    {
        File = file;
    }

    /// <summary>The file at fault.</summary>
    public string File { get; }
}
