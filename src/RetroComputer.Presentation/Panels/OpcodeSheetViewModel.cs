using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Opcode sheet panel: the instruction set of one processor the player knows, picked among the <see cref="KnownParts"/> that
/// have an opcode table (no selector when only one is known; the panel says so when none is). Read by mnemonic, each instruction
/// has its description, the flags it changes and its addressing modes with their opcode, bytes and cycles plus the cycles a page
/// crossed or a branch taken adds; or as the 16 by 16 grid of the 256 opcodes, the undefined ones included, whose cells show the
/// same card when chosen.
/// </summary>
/// <remarks>
/// The processor and the way it is read are kept with the career; a processor whose mod vanished stays in the save but is no
/// longer offered. Texts are translated when read and again when the language changes.
/// </remarks>
public sealed partial class OpcodeSheetViewModel : ObservableObject, IDisposable
{
    /// <summary>The flags of the status register in the order the sheet shows them, with their letters.</summary>
    private static readonly (string Letter, StatusFlags Flag)[] FlagOrder =
    [
        ("N", StatusFlags.Negative), ("V", StatusFlags.Overflow), ("B", StatusFlags.Break), ("D", StatusFlags.Decimal),
        ("I", StatusFlags.InterruptDisable), ("Z", StatusFlags.Zero), ("C", StatusFlags.Carry),
    ];

    private readonly Localizer? _localizer;
    private readonly PartRegistry? _parts;
    private readonly KnownParts? _known;
    private readonly bool _sandbox;
    private CareerSummary _career = new(
        0, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(), ImmutableSortedSet.Create<string>(StringComparer.Ordinal));
    private ImmutableArray<TopologyPart> _placed = [];
    private string? _chosen;
    private string? _left;
    private string? _shown;
    private OpcodeSheetMode _mode;
    private bool _stateChanged;
    private bool _read;
    private IReadOnlyList<OpcodeMnemonicCard> _allCards = [];
    private IReadOnlyList<OpcodeMnemonicCard> _cards = [];
    private IReadOnlyList<OpcodeCell> _cells = [];
    private IReadOnlyList<OpcodeGridRow> _rows = [];

    /// <param name="localizer">Translates the sheet; with none, no processor is known.</param>
    /// <param name="known">Which parts the player knows; with none, none is offered.</param>
    /// <param name="parts">The parts, whose opcode tables the sheet reads.</param>
    /// <param name="sandbox">Whether the career is the Sandbox's, where every part is known.</param>
    public OpcodeSheetViewModel(Localizer? localizer = null, KnownParts? known = null, PartRegistry? parts = null, bool sandbox = false)
    {
        _localizer = localizer;
        _known = known;
        _parts = parts;
        _sandbox = sandbox;
        Search = new OpcodeSheetSearch(this, localizer);
        if (localizer is not null)
            localizer.LanguageChanged += OnLanguageChanged;
    }

    /// <summary>
    /// The search field under the title: its text lives as long as the panel (the career is open) and is never saved. It
    /// filters <see cref="Cards"/> by mnemonic and dims the <see cref="Cells"/> that do not match in the grid.
    /// </summary>
    public OpcodeSheetSearch Search { get; }

    /// <summary>The processors the player may choose: the known parts that have an opcode table, by name in the player's language.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcodeSheetChoice> Choices { get; private set; } = [];

    /// <summary>Whether the player knows a processor; when not, the panel says so.</summary>
    public bool HasProcessor => Choices.Count > 0;

    /// <summary>Whether the panel offers a selector: with a single processor known, there is nothing to choose.</summary>
    public bool HasSelector => Choices.Count > 1;

    /// <summary>The id of the processor shown, or <see langword="null"/> while the player knows none.</summary>
    public string? ProcessorId => _shown;

    /// <summary>
    /// The choice of the processor shown, or <see langword="null"/> while none is; setting it is the player choosing in the
    /// panel, and setting it to <see langword="null"/> changes nothing.
    /// </summary>
    public OpcodeSheetChoice? Shown
    {
        get => _shown is { } id ? Choices.FirstOrDefault(choice => choice.PartId == id) : null;
        set
        {
            if (value is not null)
                Choose(value.PartId);
        }
    }

    /// <summary>How the sheet is read.</summary>
    public OpcodeSheetMode Mode
    {
        get => _mode;
        set
        {
            if (_mode == value)
                return;
            _mode = value;
            _stateChanged = true;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsByMnemonic));
            OnPropertyChanged(nameof(IsGrid));
            Search.Notify();
        }
    }

    /// <summary>Whether the sheet is read by mnemonic.</summary>
    public bool IsByMnemonic
    {
        get => _mode == OpcodeSheetMode.ByMnemonic;
        set
        {
            if (value)
                Mode = OpcodeSheetMode.ByMnemonic;
        }
    }

    /// <summary>Whether the sheet is read as the grid of the opcodes.</summary>
    public bool IsGrid
    {
        get => _mode == OpcodeSheetMode.Grid;
        set
        {
            if (value)
                Mode = OpcodeSheetMode.Grid;
        }
    }

    /// <summary>The instructions of the processor shown, by mnemonic; empty while none is shown.</summary>
    public IReadOnlyList<OpcodeMnemonicCard> Cards
    {
        get
        {
            Read();
            return _cards;
        }
    }

    /// <summary>The 256 opcodes of the processor shown, opcode <c>n</c> at index <c>n</c>: row is the high nibble, column the low.</summary>
    public IReadOnlyList<OpcodeCell> Cells
    {
        get
        {
            Read();
            return _cells;
        }
    }

    /// <summary>The labels of the columns of the grid: the low nibble, <c>0</c> to <c>F</c>.</summary>
    public IReadOnlyList<string> ColumnLabels { get; } = [.. Enumerable.Range(0, 16).Select(nibble => nibble.ToString("X", System.Globalization.CultureInfo.InvariantCulture))];

    /// <summary>The grid in its 16 rows, each labelled with the high nibble of its opcodes; empty while no processor is shown.</summary>
    public IReadOnlyList<OpcodeGridRow> GridRows
    {
        get
        {
            Read();
            return _rows;
        }
    }

    /// <summary>The opcode chosen in the grid, or <see langword="null"/> while none is.</summary>
    public int? SelectedOpcode { get; private set; }

    /// <summary>The card of the instruction of the chosen opcode, its mode marked; <see langword="null"/> when none or an undefined one is chosen.</summary>
    public OpcodeMnemonicCard? SelectedCard { get; private set; }

    /// <summary>What the processor does with the chosen opcode when no instruction has it, in words; <see langword="null"/> otherwise.</summary>
    public string? SelectedUndefined { get; private set; }

    /// <summary>The player chooses the processor to show, in the panel; one not offered cannot be chosen: nothing changes.</summary>
    public void Choose(string processorId)
    {
        ArgumentNullException.ThrowIfNull(processorId);
        if (!Choices.Any(choice => choice.PartId == processorId))
            return;
        if (processorId != _chosen)
            _stateChanged = true;
        _chosen = processorId;
        _left = null;
        Show(processorId);
    }

    /// <summary>The player chooses an opcode in the grid: the sheet shows its instruction's card, or what the processor does with it.</summary>
    public void SelectCell(int opcode)
    {
        if (opcode is < 0 or > 255 || Cells.Count != 256)
            return;
        SelectedOpcode = opcode;
        var cell = _cells[opcode];
        SelectedCard = null;
        SelectedUndefined = null;
        if (cell.Mnemonic is { } mnemonic && _allCards.FirstOrDefault(card => card.Mnemonic == mnemonic) is { } card)
            SelectedCard = card with { Modes = [.. card.Modes.Select(row => row with { IsSelected = row.Opcode == opcode })] };
        else if (TableOf(_shown) is { } table)
            SelectedUndefined = Undefined(table[(byte)opcode]);
        NotifySelection();
    }

    /// <summary>A saved career came back: the processor and the reading its player left are shown again once the processor is offered.</summary>
    public void Restore(OpcodeSheetPanelState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _left = state.Processor;
        if (_mode != state.Mode)
        {
            _mode = state.Mode;
            OnPropertyChanged(nameof(Mode));
            OnPropertyChanged(nameof(IsByMnemonic));
            OnPropertyChanged(nameof(IsGrid));
        }
        RefreshChoices();
    }

    /// <summary>What to save with the career, if it changed since it was last taken.</summary>
    public bool TryTakeState([NotNullWhen(true)] out OpcodeSheetPanelState? state)
    {
        state = _stateChanged ? new OpcodeSheetPanelState(_chosen ?? _left, _mode) : null;
        _stateChanged = false;
        return state is not null;
    }

    /// <summary>The career's summary: its unlocked techs and its inventory change which processors are known.</summary>
    public void Update(CareerSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        if (ReferenceEquals(summary, _career))
            return;
        _career = summary;
        RefreshChoices();
    }

    /// <summary>The parts placed on the build on screen, which are known whatever the Shop sells.</summary>
    public void OnPartsPlaced(ImmutableArray<TopologyPart> parts)
    {
        if (_placed == parts)
            return;
        _placed = parts;
        RefreshChoices();
    }

    public void Dispose()
    {
        Search.Dispose();
        if (_localizer is not null)
            _localizer.LanguageChanged -= OnLanguageChanged;
    }

    private OpcodeTable? TableOf(string? id) =>
        id is not null && _parts is not null && _parts.TryGet(id, out var part) ? part.Data.Opcodes : null;

    private void Show(string? processorId)
    {
        if (_shown == processorId)
            return;
        _shown = processorId;
        ClearSelection();
        Invalidate();
        Search.Notify();
        OnPropertyChanged(nameof(ProcessorId));
        OnPropertyChanged(nameof(Shown));
    }

    /// <summary>Makes the choices again, by name, from the parts known; the processor left shown comes back once it is offered.</summary>
    private void RefreshChoices()
    {
        if (_known is null || _parts is null || _localizer is null)
            return;

        var ids = _known
            .Of(_career, _placed.Where(part => part.Standing != PartStanding.Ghost).Select(part => part.Part.PartId), _sandbox)
            .Where(id => TableOf(id) is not null);
        var choices = ids
            .Select(id => new OpcodeSheetChoice(id, _parts.TryGet(id, out var part) ? _localizer[part.Data.NameKey] : id))
            .OrderBy(choice => choice.Name, StringComparer.Create(_localizer.Culture, ignoreCase: true))
            .ThenBy(choice => choice.PartId, StringComparer.Ordinal)
            .ToList();
        Choices = choices;

        var wanted = _chosen ?? _left;
        Show(wanted is not null && choices.Any(choice => choice.PartId == wanted) ? wanted : choices.FirstOrDefault()?.PartId);
        OnPropertyChanged(nameof(HasProcessor));
        OnPropertyChanged(nameof(HasSelector));
        OnPropertyChanged(nameof(Shown));
        Search.Notify();
    }

    private void Read()
    {
        if (_read)
            return;
        _read = true;
        _allCards = [];
        _cards = [];
        _cells = [];
        _rows = [];
        if (TableOf(_shown) is not { } table || _localizer is null)
            return;

        var rows = Enumerable.Range(0, 256)
            .Select(code => (Code: code, Data: table[(byte)code]))
            .ToList();
        _cells =
        [
            .. rows.Select(row => new OpcodeCell(
                row.Code, Hex(row.Code), row.Data.Mnemonic, row.Data.Mnemonic is null ? "" : Notation(row.Data.Mode), row.Data.Mnemonic is null)),
        ];
        _rows = [.. Enumerable.Range(0, 16).Select(high => new OpcodeGridRow(high.ToString("X", System.Globalization.CultureInfo.InvariantCulture), [.. _cells.Skip(high * 16).Take(16)]))];
        _allCards =
        [
            .. table.Mnemonics.Select(entry => new OpcodeMnemonicCard(
                entry.Key,
                _localizer[entry.Value.DescriptionKey],
                [.. FlagOrder.Select(flag => new OpcodeFlag(flag.Letter, entry.Value.Modifies.HasFlag(flag.Flag)))],
                [.. rows.Where(row => row.Data.Mnemonic == entry.Key).Select(row => Row(row.Code, row.Data))])),
        ];

        // The search: a card stays whole or goes; a cell is judged alone, on its own mnemonic, description and opcode.
        var typed = Search.Text;
        var descriptions = _allCards.ToDictionary(card => card.Mnemonic, card => card.Description, StringComparer.Ordinal);
        _cards = [.. _allCards.Where(card => ListSearch.Matches(typed, CardText(card)))];
        _cells = [.. _cells.Select(cell => cell with
        {
            IsDimmed = !ListSearch.Matches(typed, cell.Mnemonic is { } mnemonic
                ? $"{mnemonic}|{descriptions.GetValueOrDefault(mnemonic)}|{cell.OpcodeText}"
                : cell.OpcodeText),
        })];
        _rows = [.. Enumerable.Range(0, 16).Select(high => new OpcodeGridRow(high.ToString("X", System.Globalization.CultureInfo.InvariantCulture), [.. _cells.Skip(high * 16).Take(16)]))];
    }

    private OpcodeModeRow Row(int code, OpcodeData data) =>
        new(code, Hex(code), data.Mode, Notation(data.Mode), _localizer![ModeKey(data.Mode)], data.Bytes, data.Cycles, AddedCycles(data),
            BytesText: Format("core.ui.opcode-sheet.bytes", MessageArgument.Number("bytes", data.Bytes)),
            CyclesText: Format("core.ui.opcode-sheet.cycles", MessageArgument.Number("cycles", data.Cycles)));

    /// <summary>The note on the cycles a page crossed or a branch taken adds; <see langword="null"/> when neither adds any.</summary>
    private string? AddedCycles(OpcodeData data)
    {
        var taken = data.BranchTakenCycles;
        var page = data.PageCrossedCycles;
        if (data.Mode is AddressingMode.Relative or AddressingMode.ZeroPageRelative)
        {
            if (taken > 0 && page > 0)
                return Format("core.ui.opcode-sheet.branch-taken", MessageArgument.Number("taken", taken), MessageArgument.Number("far", taken + page));
            if (taken > 0)
                return Format("core.ui.opcode-sheet.branch-taken-only", MessageArgument.Number("taken", taken));
            if (page > 0)
                return Format("core.ui.opcode-sheet.branch-always-page", MessageArgument.Number("far", page));
            return null;
        }

        return page > 0 ? Format("core.ui.opcode-sheet.page-crossed", MessageArgument.Number("cycles", page)) : null;
    }

    private string Undefined(OpcodeData data) =>
        Format("core.ui.opcode-sheet.undefined", MessageArgument.Number("bytes", data.Bytes), MessageArgument.Number("cycles", data.Cycles));

    private string Format(string key, params MessageArgument[] arguments) => _localizer!.Format(new Message(key, arguments));

    private static string Hex(int code) => $"${code:X2}";

    /// <summary>The datasheet's notation of a mode, never translated.</summary>
    internal static string Notation(AddressingMode mode) => mode switch
    {
        AddressingMode.Implied => "i",
        AddressingMode.Accumulator => "A",
        AddressingMode.Immediate => "#",
        AddressingMode.ZeroPage => "zp",
        AddressingMode.ZeroPageX => "zp,x",
        AddressingMode.ZeroPageY => "zp,y",
        AddressingMode.ZeroPageXIndirect => "(zp,x)",
        AddressingMode.ZeroPageIndirectY => "(zp),y",
        AddressingMode.ZeroPageIndirect => "(zp)",
        AddressingMode.Absolute => "a",
        AddressingMode.AbsoluteX => "a,x",
        AddressingMode.AbsoluteY => "a,y",
        AddressingMode.AbsoluteIndirect => "(a)",
        AddressingMode.AbsoluteXIndirect => "(a,x)",
        AddressingMode.Relative => "r",
        AddressingMode.ZeroPageRelative => "zp,r",
        _ => "s",
    };

    /// <summary>The key of the name of a mode.</summary>
    private static string ModeKey(AddressingMode mode) => mode switch
    {
        AddressingMode.Implied => "core.ui.opcode-sheet.mode.implied",
        AddressingMode.Accumulator => "core.ui.opcode-sheet.mode.accumulator",
        AddressingMode.Immediate => "core.ui.opcode-sheet.mode.immediate",
        AddressingMode.ZeroPage => "core.ui.opcode-sheet.mode.zero-page",
        AddressingMode.ZeroPageX => "core.ui.opcode-sheet.mode.zero-page-x",
        AddressingMode.ZeroPageY => "core.ui.opcode-sheet.mode.zero-page-y",
        AddressingMode.ZeroPageXIndirect => "core.ui.opcode-sheet.mode.zero-page-x-indirect",
        AddressingMode.ZeroPageIndirectY => "core.ui.opcode-sheet.mode.zero-page-indirect-y",
        AddressingMode.ZeroPageIndirect => "core.ui.opcode-sheet.mode.zero-page-indirect",
        AddressingMode.Absolute => "core.ui.opcode-sheet.mode.absolute",
        AddressingMode.AbsoluteX => "core.ui.opcode-sheet.mode.absolute-x",
        AddressingMode.AbsoluteY => "core.ui.opcode-sheet.mode.absolute-y",
        AddressingMode.AbsoluteIndirect => "core.ui.opcode-sheet.mode.absolute-indirect",
        AddressingMode.AbsoluteXIndirect => "core.ui.opcode-sheet.mode.absolute-x-indirect",
        AddressingMode.Relative => "core.ui.opcode-sheet.mode.relative",
        AddressingMode.ZeroPageRelative => "core.ui.opcode-sheet.mode.zero-page-relative",
        _ => "core.ui.opcode-sheet.mode.stack",
    };

    private void ClearSelection()
    {
        SelectedOpcode = null;
        SelectedCard = null;
        SelectedUndefined = null;
        NotifySelection();
    }

    private void NotifySelection()
    {
        OnPropertyChanged(nameof(SelectedOpcode));
        OnPropertyChanged(nameof(SelectedCard));
        OnPropertyChanged(nameof(SelectedUndefined));
    }

    /// <summary>What the search looks at on a card: the mnemonic, the description and the opcodes in hexadecimal.</summary>
    private static string CardText(OpcodeMnemonicCard card) =>
        $"{card.Mnemonic}|{card.Description}|{string.Join('|', card.Modes.Select(mode => mode.OpcodeText))}";

    /// <summary>The text of the search changed: filters again.</summary>
    internal void SearchChanged()
    {
        Invalidate();
        Search.Notify();
    }

    /// <summary>Whether the search lets nothing through in the way the sheet is read now.</summary>
    internal bool HasNoMatch
    {
        get
        {
            Read();
            return HasProcessor && (IsGrid ? _cells.All(cell => cell.IsDimmed) : _cards.Count == 0);
        }
    }

    private void Invalidate()
    {
        _read = false;
        OnPropertyChanged(nameof(Cards));
        OnPropertyChanged(nameof(Cells));
        OnPropertyChanged(nameof(GridRows));
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        var selected = SelectedOpcode;
        RefreshChoices();
        Invalidate();
        if (selected is { } opcode)
            SelectCell(opcode);
    }
}

/// <summary>A processor the player may choose in the Opcode sheet.</summary>
/// <param name="PartId">The part's id: <c>core.w65c02s</c>.</param>
/// <param name="Name">Its name in the player's language.</param>
public sealed record OpcodeSheetChoice(string PartId, string Name);

/// <summary>One instruction of the sheet: what it does, the flags it changes and its addressing modes.</summary>
/// <param name="Mnemonic">The mnemonic: <c>LDA</c>.</param>
/// <param name="Description">Its short description, in the player's language.</param>
/// <param name="Flags">The flags N V B D I Z C in that order, each saying whether the instruction changes it.</param>
/// <param name="Modes">Its addressing modes, in the order of their opcodes.</param>
public sealed record OpcodeMnemonicCard(string Mnemonic, string Description, IReadOnlyList<OpcodeFlag> Flags, IReadOnlyList<OpcodeModeRow> Modes);

/// <summary>A flag of the status register, on a card.</summary>
/// <param name="Letter">Its letter: <c>N</c>.</param>
/// <param name="Modified">Whether the instruction changes it.</param>
public sealed record OpcodeFlag(string Letter, bool Modified);

/// <summary>One addressing mode of an instruction.</summary>
/// <param name="Opcode">Its opcode, 0 to 255.</param>
/// <param name="OpcodeText">The opcode in hexadecimal: <c>$A9</c>.</param>
/// <param name="Mode">The addressing mode.</param>
/// <param name="Notation">The datasheet's notation of the mode, never translated: <c>#</c>, <c>zp,x</c>.</param>
/// <param name="Name">The name of the mode in the player's language.</param>
/// <param name="Bytes">How many bytes the instruction takes, opcode included.</param>
/// <param name="Cycles">The cycles it takes on its shortest path.</param>
/// <param name="AddedCycles">The note on the cycles a page crossed or a branch taken adds; <see langword="null"/> when there is none.</param>
/// <param name="IsSelected">Whether the opcode is the one chosen in the grid.</param>
/// <param name="BytesText">The bytes, written for the language: <c>2 bytes</c>.</param>
/// <param name="CyclesText">The cycles, written for the language: <c>4 cycles</c>.</param>
public sealed record OpcodeModeRow(
    int Opcode, string OpcodeText, AddressingMode Mode, string Notation, string Name, int Bytes, int Cycles, string? AddedCycles,
    bool IsSelected = false, string BytesText = "", string CyclesText = "");

/// <summary>A row of the grid: the 16 opcodes that share a high nibble.</summary>
/// <param name="Label">The high nibble, <c>0</c> to <c>F</c>.</param>
/// <param name="Cells">Its 16 cells, by low nibble.</param>
public sealed record OpcodeGridRow(string Label, IReadOnlyList<OpcodeCell> Cells);

/// <summary>A cell of the grid.</summary>
/// <param name="Opcode">The opcode, 0 to 255: row <c>Opcode &gt;&gt; 4</c>, column <c>Opcode &amp; 15</c>.</param>
/// <param name="OpcodeText">The opcode in hexadecimal: <c>$A9</c>.</param>
/// <param name="Mnemonic">The instruction, or <see langword="null"/> for an undefined opcode.</param>
/// <param name="ModeText">The notation of the addressing mode; empty for an undefined opcode.</param>
/// <param name="IsUndefined">Whether the opcode is undefined, which the grid greys.</param>
/// <param name="IsDimmed">Whether the search does not match the cell: dimmed, still in its place and clickable.</param>
public sealed record OpcodeCell(int Opcode, string OpcodeText, string? Mnemonic, string ModeText, bool IsUndefined, bool IsDimmed = false);

/// <summary>
/// The search field of the Opcode sheet. It looks at the mnemonic, the description in the player's language and the opcode in
/// hexadecimal (<c>$A9</c>), never at the addressing mode, its notation nor the flags, with the matching rule of the Shop.
/// </summary>
public sealed partial class OpcodeSheetSearch : ObservableObject, ISearchField, IDisposable
{
    private readonly OpcodeSheetViewModel _sheet;
    private readonly Localizer _localizer;

    internal OpcodeSheetSearch(OpcodeSheetViewModel sheet, Localizer? localizer)
    {
        _sheet = sheet;
        localizer ??= new Localizer();
        _localizer = localizer;
        NoMatch = new MessageText(localizer, new Message(NoMatchKey, MessageArgument.Raw("text", "")));
    }

    private const string NoMatchKey = "core.ui.opcode-sheet.no-match";

    /// <summary>What is typed in the field.</summary>
    [ObservableProperty]
    public partial string Text { get; set; } = "";

    /// <summary>The field is shown while a processor is, which is what there is to search.</summary>
    public bool IsFieldVisible => _sheet.HasProcessor;

    /// <summary>The message for a search with no result, quoting the text typed.</summary>
    [ObservableProperty]
    public partial MessageText NoMatch { get; private set; }

    /// <summary>Whether the text lets nothing through in the way the sheet is read now.</summary>
    public bool IsNoMatchShown => _sheet.HasNoMatch && Text.Trim().Length > 0;

    partial void OnTextChanged(string value)
    {
        var old = NoMatch;
        NoMatch = new MessageText(_localizer, new Message(NoMatchKey, MessageArgument.Raw("text", value.Trim())));
        old.Dispose();
        _sheet.SearchChanged();
    }

    internal void Notify()
    {
        OnPropertyChanged(nameof(IsFieldVisible));
        OnPropertyChanged(nameof(IsNoMatchShown));
    }

    public void Dispose() => NoMatch.Dispose();
}
