using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Editor's Assembly tab, which <em>Assembly</em> opens: the source the player writes, coloured from the typed
/// segments of the assembler of the processor placed, "Assemble", the errors of the last assembly with their translated
/// message, and whether the image is no longer up to date. Every change to the source is a command, so the career keeps
/// it; the tab follows the career summary's source again once the logic thread has applied every command it sent, as when a
/// career opens or a chip is read back.
/// </summary>
public sealed partial class AssemblyViewModel : ObservableObject
{
    private readonly ViewChannels _channels;
    private readonly Localizer _localizer;
    private readonly PartRegistry _parts;
    private IAssembler? _assembler;
    private long _lastSent;
    private long _lastAssemble = -1;
    private bool _following;

    /// <param name="channels">Where its commands are sent.</param>
    /// <param name="localizer">Translates the errors' messages.</param>
    /// <param name="parts">The parts the game knows, whose assemblers colour the source.</param>
    public AssemblyViewModel(ViewChannels channels, Localizer localizer, PartRegistry parts)
    {
        _channels = channels;
        _localizer = localizer;
        _parts = parts;
        _assembler = FirstAssembler(parts.Parts.Select(part => part.Data));
        Segments = Highlight(Source);
    }

    /// <summary>Whether an unlocked tech has opened the tab.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    /// <summary>The source, as the player types it; each change is sent to the career.</summary>
    [ObservableProperty]
    public partial string Source { get; set; } = "";

    /// <summary>
    /// What each piece of the source is, for the editor to colour, as the assembler of the processor placed reads it, or the
    /// first assembler the game knows while no processor is placed.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<SourceSegment> Segments { get; private set; }

    /// <summary>The errors of the last "Assemble", in the order of the source; none once the source changes again.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<AssemblyErrorView> Errors { get; private set; } = [];

    /// <summary>Whether the source and the image no longer match, as the career says.</summary>
    [ObservableProperty]
    public partial bool IsOutOfDate { get; private set; }

    /// <summary>Whether the last "Assemble" put its image in the Editor.</summary>
    [ObservableProperty]
    public partial bool IsAssembled { get; private set; }

    /// <summary>
    /// Follows the career summary: whether the image is up to date, and its source once the logic thread has applied every
    /// command the tab sent; the assembler of the processor placed colours it.
    /// </summary>
    public void OnSnapshot(Snapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var assembler = FirstAssembler(snapshot.Topology.Parts.Select(part => _parts.TryGet(part.Part.PartId, out var registered) ? registered.Data : null))
            ?? FirstAssembler(_parts.Parts.Select(part => part.Data));
        if (assembler != _assembler)
        {
            _assembler = assembler;
            Segments = Highlight(Source);
        }
        if (snapshot.Career.Version == 0 || snapshot.LastCommandId < _lastSent)
            return;
        IsOutOfDate = snapshot.Career.IsEditorOutOfDate;
        if (snapshot.Career.EditorSource != Source)
        {
            _following = true;
            Source = snapshot.Career.EditorSource;
            _following = false;
        }
    }

    /// <summary>The answer to its "Assemble": the errors, each with its message in the player's language, or none.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        if (gameEvent is not SourceAssembled assembled || assembled.CommandId != _lastAssemble)
            return;
        DisposeErrors();
        Errors = [.. assembled.Errors.Select(error => new AssemblyErrorView(
            _localizer, error.Line, error.Column, LengthAt(error.Line, error.Column),
            new Message(error.Key, [.. error.Arguments.Select(ToMessageArgument)])))];
        IsAssembled = assembled.Succeeded;
    }

    /// <summary>Assembles the source into the Editor's image.</summary>
    [RelayCommand]
    private void Assemble() => _lastSent = _lastAssemble = _channels.Send(id => new AssembleEditorSource(id));

    partial void OnSourceChanged(string value)
    {
        Segments = Highlight(value);
        if (_following)
            return;
        DisposeErrors();
        Errors = [];
        IsAssembled = false;
        _lastSent = _channels.Send(id => new SetEditorSource(id, value));
    }

    /// <summary>The segments of a source, an error's included; none without an assembler.</summary>
    private IReadOnlyList<SourceSegment> Highlight(string source) => _assembler?.Assemble(source).Segments ?? [];

    /// <summary>How far an error's underline reaches: the error segment found there, or the word that starts there.</summary>
    private int LengthAt(int line, int column)
    {
        foreach (var segment in Segments)
        {
            if (segment.Kind == SegmentKind.Error && segment.Line == line && segment.Column == column)
                return segment.Length;
        }
        var lines = Source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        if (line < 1 || line > lines.Length)
            return 1;
        var text = lines[line - 1];
        var start = Math.Clamp(column - 1, 0, text.Length);
        var end = start;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
            end++;
        return Math.Max(1, end - start);
    }

    private void DisposeErrors()
    {
        foreach (var error in Errors)
            error.Dispose();
    }

    private static IAssembler? FirstAssembler(IEnumerable<PartData?> parts)
    {
        foreach (var data in parts)
        {
            if (data?.Assembler is { } assembler)
                return assembler;
        }
        return null;
    }

    internal static MessageArgument ToMessageArgument(TextArgument argument) => argument.Kind switch
    {
        TextArgumentKind.Key => MessageArgument.Key(argument.Name, argument.Text),
        TextArgumentKind.Number => MessageArgument.Number(argument.Name, argument.Value, argument.Decimals),
        TextArgumentKind.Quantity => MessageArgument.Quantity(argument.Name, argument.Value, new Unit(argument.Text), argument.Decimals),
        _ => MessageArgument.Raw(argument.Name, argument.Text),
    };
}

/// <summary>An error of the last assembly, as the Assembly tab underlines and lists it, its text formatted again when the language changes.</summary>
public sealed class AssemblyErrorView : ObservableObject, IDisposable
{
    private readonly Localizer _localizer;

    /// <param name="localizer">Translates it.</param>
    /// <param name="line">Its line, from 1.</param>
    /// <param name="column">Its column, from 1.</param>
    /// <param name="length">How many characters its underline covers, at least 1.</param>
    /// <param name="message">Its message, the assembler's key and arguments.</param>
    public AssemblyErrorView(Localizer localizer, int line, int column, int length, Message message)
    {
        _localizer = localizer;
        Line = line;
        Column = column;
        Length = length;
        Message = message;
        _localizer.LanguageChanged += OnLanguageChanged;
    }

    /// <summary>Its line, from 1.</summary>
    public int Line { get; }

    /// <summary>Its column, from 1.</summary>
    public int Column { get; }

    /// <summary>How many characters its underline covers, at least 1.</summary>
    public int Length { get; }

    /// <summary>Its message, the assembler's key and arguments.</summary>
    public Message Message { get; }

    /// <summary>Its message alone, in the player's language: the underline's tip.</summary>
    public string MessageText => _localizer.Format(Message);

    /// <summary>"Line 2, column 1: …", in the player's language.</summary>
    public string Text => _localizer.Format(new Message("core.ui.editor.error-at",
        MessageArgument.Number("line", Line), MessageArgument.Number("column", Column), MessageArgument.Raw("message", MessageText)));

    public void Dispose() => _localizer.LanguageChanged -= OnLanguageChanged;

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(MessageText));
        OnPropertyChanged(nameof(Text));
    }
}
