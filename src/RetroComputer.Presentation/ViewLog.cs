using System.Diagnostics;

namespace RetroComputer.Presentation;

/// <summary>
/// The view's log: what went wrong in the view without stopping anything, such as a part's drawing that
/// threw. Kept for the session and written to the trace.
/// </summary>
public sealed class ViewLog
{
    private readonly List<ViewLogEntry> _entries = [];

    /// <summary>Every entry written so far, in order.</summary>
    public IReadOnlyList<ViewLogEntry> Entries => _entries;

    public void Write(ViewLogEntry entry)
    {
        _entries.Add(entry);
        Trace.WriteLine(entry.ToString());
    }
}

/// <summary>An entry of the <see cref="ViewLog"/>.</summary>
public abstract record ViewLogEntry;

/// <summary>A part's drawing threw: its part is drawn as its package alone.</summary>
/// <param name="ModId">The mod the part comes from.</param>
/// <param name="PartId">The part: <c>core.w65c02s</c>.</param>
/// <param name="PlacedId">Its id in the build.</param>
/// <param name="Exception">What its drawing threw.</param>
public sealed record PartDrawingFailed(string ModId, string PartId, int PlacedId, Exception Exception) : ViewLogEntry
{
    public override string ToString() => $"The drawing of {PartId} (mod {ModId}, part {PlacedId}) threw: {Exception}";
}
