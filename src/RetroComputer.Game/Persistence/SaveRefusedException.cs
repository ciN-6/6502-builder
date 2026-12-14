using RetroComputer.Game.Logic;

namespace RetroComputer.Game.Persistence;

/// <summary>
/// A saved file the game will not read, or will not write over: newer than the game, unreadable, or holding a
/// part the game no longer knows as it was placed. The file is left untouched. Text crosses as a key.
/// </summary>
public sealed class SaveRefusedException : Exception
{
    public SaveRefusedException(string messageKey, IReadOnlyList<EventArgument> arguments, string path, Exception? inner = null)
        : base($"The saved file '{path}' is refused: {messageKey}.", inner)
    {
        MessageKey = messageKey;
        Arguments = arguments;
        Path = path;
    }

    /// <summary>The key of the reason, such as <c>core.rejected.save-newer</c>.</summary>
    public string MessageKey { get; }

    /// <summary>The reason's arguments.</summary>
    public IReadOnlyList<EventArgument> Arguments { get; }

    /// <summary>The file refused.</summary>
    public string Path { get; }
}
