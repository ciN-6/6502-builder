using System.Collections.Immutable;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game;
using RetroComputer.Game.Logic;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Editor panel in hex: the Editor's image eight bytes a row, narrow enough for a drawer, each row with its chip address (<c>$0000</c>–<c>$7FFF</c>)
/// and the CPU address that reaches it (<c>$8000</c>–<c>$FFFF</c>), a cursor on one byte, typed over two hex digits at a
/// time, "fill with byte" and "go to an address". Every change is a command; the panel shows it at once and follows the
/// career summary again once the logic thread has applied it, which takes back an edit it refused. Its undo is its own,
/// independent of any undo of the build, and lives as long as the career is shown. Only the rows on screen are made.
/// </summary>
public sealed partial class EditorViewModel : ObservableObject
{
    /// <summary>How many bytes a row shows.</summary>
    public const int BytesPerRow = 8;

    /// <summary>How many rows the image takes.</summary>
    public const int RowCount = EditorImage.Size / BytesPerRow;

    /// <summary>Where the image sits for the processor: chip address <c>$0000</c> is CPU address <c>$8000</c>.</summary>
    public const int CpuBase = EditorImage.CpuBase;

    private readonly ViewChannels _channels;
    private readonly byte[] _image = new byte[EditorImage.Size];
    private readonly Stack<EditorEdit> _undo = new();
    private readonly Stack<EditorEdit> _redo = new();
    private ImmutableArray<byte> _shown;
    private long _lastSent;

    /// <param name="channels">Where its commands are sent.</param>
    /// <param name="assembly">Its Assembly tab, which a tech opens; none for an Editor in hex only.</param>
    public EditorViewModel(ViewChannels channels, AssemblyViewModel? assembly = null)
    {
        _channels = channels;
        Assembly = assembly;
        if (assembly is not null)
        {
            assembly.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName != nameof(AssemblyViewModel.IsOpen))
                    return;
                OnPropertyChanged(nameof(IsAssemblyOpen));
                ShowsAssembly = assembly.IsOpen;
            };
        }
        Array.Fill(_image, EditorImage.Erased);
        VisibleRows = Rows();
    }

    /// <summary>The Assembly tab, beside the hex one once a tech opens it; none for an Editor in hex only.</summary>
    public AssemblyViewModel? Assembly { get; }

    /// <summary>Whether a tech has opened the Assembly tab, so that the tabs show.</summary>
    public bool IsAssemblyOpen => Assembly?.IsOpen == true;

    /// <summary>Whether the Assembly tab is in front, as it is once a tech opens it; the hex tab otherwise.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsHex))]
    public partial bool ShowsAssembly { get; private set; }

    /// <summary>Whether the hex tab is in front.</summary>
    public bool ShowsHex => !ShowsAssembly;

    /// <summary>Brings the Assembly tab to the front, once open.</summary>
    [RelayCommand]
    private void ShowAssembly() => ShowsAssembly = IsAssemblyOpen;

    /// <summary>Brings the hex tab to the front.</summary>
    [RelayCommand]
    private void ShowHex() => ShowsAssembly = false;

    /// <summary>The image as the panel shows it, from chip address <c>$0000</c>.</summary>
    public ReadOnlySpan<byte> Image => _image;

    /// <summary>The chip address of the byte under the cursor.</summary>
    [ObservableProperty]
    public partial int Cursor { get; private set; }

    /// <summary>The first hex digit typed over the byte under the cursor, waiting for its second; none otherwise.</summary>
    [ObservableProperty]
    public partial char? PendingDigit { get; private set; }

    /// <summary>The first row on screen.</summary>
    [ObservableProperty]
    public partial int TopRow { get; private set; }

    /// <summary>How many rows fit on screen, as the view measures it; at least one.</summary>
    public int VisibleRowCount
    {
        get;
        set
        {
            if (SetProperty(ref field, Math.Clamp(value, 1, RowCount)))
                ScrollTo(TopRow);
        }
    } = 32;

    /// <summary>The rows on screen, and those only: from <see cref="TopRow"/>, <see cref="VisibleRowCount"/> of them at most.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<EditorRow> VisibleRows { get; private set; }

    /// <summary>The byte "fill" writes everywhere, typed in hex: <c>EA</c> or <c>$EA</c>.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FillCommand))]
    public partial string FillText { get; set; } = "EA";

    /// <summary>
    /// The address "go to" moves the cursor to, typed in hex: a chip address, <c>$7FFC</c>, or the CPU address that
    /// reaches it, <c>$FFFC</c>.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GoToCommand))]
    public partial string GoToText { get; set; } = "";

    /// <summary>Whether there is an edit to take back.</summary>
    public bool CanUndo => _undo.Count > 0;

    /// <summary>Whether there is an edit taken back to make again.</summary>
    public bool CanRedo => _redo.Count > 0;

    /// <summary>
    /// Follows the career summary's image once the logic thread has applied every command the panel sent: a career
    /// opened, or an edit refused, shows as the logic thread has it.
    /// </summary>
    public void OnSnapshot(Snapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Assembly?.OnSnapshot(snapshot);
        var image = snapshot.Career.Editor;
        if (image.Length != EditorImage.Size || image == _shown || snapshot.LastCommandId < _lastSent)
            return;
        _shown = image;
        image.CopyTo(_image);
        Refresh();
    }

    /// <summary>
    /// A hex digit typed: the first of a byte waits under the cursor, the second writes the byte and moves the cursor to the
    /// next. Anything else, a space included, does nothing.
    /// </summary>
    /// <returns>Whether it was a hex digit.</returns>
    public bool Type(char digit)
    {
        if (!char.IsAsciiHexDigit(digit))
            return false;
        digit = char.ToUpperInvariant(digit);
        if (PendingDigit is not { } first)
        {
            PendingDigit = digit;
            VisibleRows = Rows();
            return true;
        }

        PendingDigit = null;
        var value = byte.Parse([first, digit], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        Edit(new EditorEdit(Cursor, [_image[Cursor]], [value], Fill: null));
        MoveCursorTo(Math.Min(Cursor + 1, EditorImage.Size - 1));
        return true;
    }

    /// <summary>Moves the cursor by <paramref name="bytes"/>, kept inside the image, dropping a digit typed alone.</summary>
    public void MoveCursor(int bytes) => MoveCursorTo((int)Math.Clamp((long)Cursor + bytes, 0, EditorImage.Size - 1));

    /// <summary>Moves the cursor to a chip address, kept inside the image, and scrolls it into view.</summary>
    public void MoveCursorTo(int offset)
    {
        PendingDigit = null;
        Cursor = Math.Clamp(offset, 0, EditorImage.Size - 1);
        var row = Cursor / BytesPerRow;
        if (row < TopRow)
            ScrollTo(row);
        else if (row >= TopRow + VisibleRowCount)
            ScrollTo(row - VisibleRowCount + 1);
        else
            VisibleRows = Rows();
    }

    /// <summary>Scrolls by <paramref name="rows"/>, the cursor staying where it is.</summary>
    public void ScrollBy(int rows) => ScrollTo(TopRow + rows);

    /// <summary>Scrolls so that <paramref name="row"/> is the first on screen, as far as the image goes.</summary>
    public void ScrollTo(int row)
    {
        TopRow = Math.Clamp(row, 0, RowCount - VisibleRowCount);
        VisibleRows = Rows();
    }

    /// <summary>Fills the whole image with the byte of <see cref="FillText"/>.</summary>
    [RelayCommand(CanExecute = nameof(CanFill))]
    private void Fill()
    {
        if (!TryParseHex(FillText, byte.MaxValue, out var value))
            return;
        PendingDigit = null;
        Edit(new EditorEdit(0, [.. _image], After: null, Fill: (byte)value));
    }

    private bool CanFill() => TryParseHex(FillText, byte.MaxValue, out _);

    /// <summary>Moves the cursor to the address of <see cref="GoToText"/>.</summary>
    [RelayCommand(CanExecute = nameof(CanGoTo))]
    private void GoTo()
    {
        if (!TryParseAddress(GoToText, out var offset))
            return;
        MoveCursorTo(offset);
        // Its row in the middle of the screen, with what comes before and after it in view.
        ScrollTo(offset / BytesPerRow - VisibleRowCount / 2);
    }

    private bool CanGoTo() => TryParseAddress(GoToText, out _);

    /// <summary>Takes back the last edit, writing back the bytes it replaced, and puts the cursor where it was made.</summary>
    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        if (!_undo.TryPop(out var edit))
            return;
        _redo.Push(edit);
        PendingDigit = null;
        Apply(edit.Offset, edit.Before);
        Send(edit.Offset, edit.Before);
        Moved(edit);
    }

    /// <summary>Makes the last edit taken back again.</summary>
    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        if (!_redo.TryPop(out var edit))
            return;
        _undo.Push(edit);
        PendingDigit = null;
        Make(edit);
        Moved(edit);
    }

    /// <summary>
    /// Reads a chip address typed in hex, with or without <c>$</c>: <c>$0000</c>–<c>$7FFF</c> as it is, a CPU address
    /// <c>$8000</c>–<c>$FFFF</c> as the chip address it reaches.
    /// </summary>
    public static bool TryParseAddress(string? text, out int offset)
    {
        offset = 0;
        if (!TryParseHex(text, 0xFFFF, out var address))
            return false;
        offset = address >= CpuBase ? address - CpuBase : address;
        return true;
    }

    /// <summary>The text of a row of the image, as <see cref="VisibleRows"/> holds it.</summary>
    public EditorRow Row(int row)
    {
        var offset = row * BytesPerRow;
        var cells = new string[BytesPerRow];
        for (var column = 0; column < BytesPerRow; column++)
        {
            var at = offset + column;
            cells[column] = at == Cursor && PendingDigit is { } digit
                ? $"{digit}_"
                : _image[at].ToString("X2", CultureInfo.InvariantCulture);
        }
        var cursorColumn = Cursor / BytesPerRow == row ? Cursor % BytesPerRow : -1;
        return new EditorRow(row, $"{offset:X4}", $"{offset + CpuBase:X4}", cells, cursorColumn);
    }

    private static bool TryParseHex(string? text, int max, out int value)
    {
        value = 0;
        var digits = (text ?? "").Trim();
        if (digits.StartsWith('$'))
            digits = digits[1..];
        else if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            digits = digits[2..];
        return digits.Length is > 0 and <= 4
            && int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value)
            && value <= max;
    }

    private void Edit(EditorEdit edit)
    {
        _undo.Push(edit);
        _redo.Clear();
        Make(edit);
    }

    private void Make(EditorEdit edit)
    {
        if (edit.Fill is { } value)
        {
            Array.Fill(_image, value);
            _lastSent = _channels.Send(id => new FillEditorImage(id, value));
            Refresh();
            return;
        }
        Apply(edit.Offset, edit.After!);
        Send(edit.Offset, edit.After!);
    }

    private void Apply(int offset, byte[] bytes)
    {
        bytes.CopyTo(_image, offset);
        Refresh();
    }

    private void Send(int offset, byte[] bytes)
    {
        var written = ImmutableArray.Create(bytes);
        _lastSent = _channels.Send(id => new WriteEditorBytes(id, offset, written));
    }

    /// <summary>The cursor goes where an edit taken back or made again was made: a typed byte's address; a fill keeps it.</summary>
    private void Moved(EditorEdit edit)
    {
        if (edit.Fill is null)
            MoveCursorTo(edit.Offset);
    }

    private void Refresh()
    {
        VisibleRows = Rows();
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
    }

    private EditorRow[] Rows()
    {
        var count = Math.Min(VisibleRowCount, RowCount - TopRow);
        var rows = new EditorRow[count];
        for (var index = 0; index < count; index++)
            rows[index] = Row(TopRow + index);
        return rows;
    }

    /// <summary>One edit, as undo takes it back: the bytes from <paramref name="Offset"/> before and after, or a fill.</summary>
    private sealed record EditorEdit(int Offset, byte[] Before, byte[]? After, byte? Fill);
}

/// <summary>One row of the Editor in hex.</summary>
/// <param name="Row">Its index, from 0.</param>
/// <param name="ChipAddress">The chip address of its first byte, four hex digits: <c>7FF8</c>.</param>
/// <param name="CpuAddress">The CPU address that reaches it: <c>FFF8</c>.</param>
/// <param name="Cells">Its bytes, two hex digits each; the byte under the cursor shows a digit typed alone followed by <c>_</c>.</param>
/// <param name="CursorColumn">Which of its bytes is under the cursor; -1 for none.</param>
public sealed record EditorRow(int Row, string ChipAddress, string CpuAddress, IReadOnlyList<string> Cells, int CursorColumn)
{
    /// <summary>Its bytes as one line, separated by spaces.</summary>
    public string Hex => string.Join(' ', Cells);
}
