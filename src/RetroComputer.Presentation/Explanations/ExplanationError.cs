namespace RetroComputer.Presentation.Explanations;

/// <summary>Why an explanation file cannot be read, and where: shown in the mod list.</summary>
/// <param name="File">The file.</param>
/// <param name="Line">The line, from 1.</param>
/// <param name="Column">The column, from 1.</param>
/// <param name="Reason">What is wrong, in English, as the mod loader's errors.</param>
public sealed record ExplanationError(string File, int Line, int Column, string Reason)
{
    /// <inheritdoc/>
    public override string ToString() => $"{File}({Line},{Column}): {Reason}";
}
