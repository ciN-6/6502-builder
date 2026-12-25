using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game;
using RetroComputer.Game.Drawers;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Instruments;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Screens;

/// <summary>
/// The one screen of a career (ADR-0011): the workbench on screen in the centre, a fixed top bar and four
/// drawers holding the panels as tabs.
/// </summary>
public sealed partial class CareerViewModel : ScreenViewModel
{
    private readonly Localizer _localizer;
    private readonly Action _mainMenu;
    private readonly ViewChannels _channels;
    private bool _isPowered;
    private long _powerCommandId;
    private bool _layoutChanged;
    private readonly TechTree _techs;
    private long _careerVersion = -1;
    private readonly Queue<(Message Message, string? TechId)> _announcements = new();
    private string? _announcedTech;
    private bool _announcedThisTake;
    private long _undoVersion = -1;
    private readonly PartRegistry _parts;

    /// <param name="localizer">Translates the screen's texts.</param>
    /// <param name="mainMenu">Goes back to the main menu.</param>
    /// <param name="time">The clock notices go by; the system's unless a test passes its own.</param>
    /// <param name="channels">The three channels to the logic thread, numbered with the shell's commands if they are <see cref="ViewChannels"/>; with none, commands go nowhere.</param>
    /// <param name="parts">The parts the game knows; none unless given.</param>
    /// <param name="log">The view's log; a new one unless given.</param>
    /// <param name="explanations">The techs' explanations, which the Instruction panel shows; none unless given.</param>
    /// <param name="techs">The tech tree, whose techs say which panels they open; none unless given.</param>
    /// <param name="sketches">The sketches of the mods loaded, which instruments' faces show; none unless given.</param>
    /// <param name="datasheets">The written parts of the parts' datasheets, from the mods loaded; none unless given.</param>
    /// <param name="zooms">The player's Zoom of every panel, kept in the settings; every panel at 100% unless given.</param>
    public CareerViewModel(
        Localizer localizer, Action mainMenu, TimeProvider? time = null,
        ILogicChannels? channels = null, PartRegistry? parts = null, ViewLog? log = null, TechExplanations? explanations = null,
        TechTree? techs = null, Sketches? sketches = null, PartDatasheets? datasheets = null,
        PanelZooms? zooms = null)
    {
        _techs = techs ?? Game.TechTree.Empty;
        _localizer = localizer;
        _mainMenu = mainMenu;
        _channels = ViewChannels.Of(channels ?? NoLogic.Instance);
        time ??= TimeProvider.System;

        Drawers = new DrawersViewModel(
            localizer, CorePanels.All, zooms: zooms,
            dynamic: new DynamicPanels(DefineDatasheet, DatasheetContent));
        // What a career starts with; the other panels wait for the tech that opens them or the part that
        // makes them useful.
        foreach (var id in (string[])[CorePanels.ControlPanel, CorePanels.Inventory, CorePanels.Shop, CorePanels.Instruction, CorePanels.TechTree, CorePanels.Calculator, CorePanels.OpcodeSheet])
            Drawers.MakeAvailable(id);
        Drawers.LayoutChanged += OnLayoutChanged;
        Drawers.DatasheetsChanged += OnDatasheetsChanged;

        WorkbenchName = new MessageText(localizer, new Message("core.ui.workbench.main-build"));
        MoneyText = MoneyMessage(Money);
        AchievedSpeed = new AchievedSpeedViewModel(localizer, time);
        Announcement = new Notice(localizer, time, TimeSpan.FromSeconds(5));
        Announcement.Hidden += (_, _) => ShowNextAnnouncement();
        Announcement.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Notice.Text))
                OnPropertyChanged(nameof(AnnouncementOpensTech));
        };
        Refusal = new Notice(localizer, time, TimeSpan.FromSeconds(3), NoticeKind.Trouble);
        UndoNotice = new Notice(localizer, time, TimeSpan.FromSeconds(2), NoticeKind.Undone);
        UndoTip = TipOf(null, undo: true);
        RedoTip = TipOf(null, undo: false);
        parts ??= new PartRegistry();
        _parts = parts;
        Workbench = new WorkbenchViewModel(_channels, parts, localizer, OnCommandRefused, log, OnTechUnlocked);
        Drawers.SetPanelContent(CorePanels.Inventory, Workbench.Inventory);
        ControlPanel = new ControlPanelViewModel(_channels, localizer, () => IsPowered, on => IsPowered = on, Workbench.HighlightPlaced, Workbench.Inventory, Workbench.ReservePlacedId, Workbench);
        Drawers.SetPanelContent(CorePanels.ControlPanel, ControlPanel);
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsPowered))
                ControlPanel.OnPowerChanged();
        };
        Shop = new ShopViewModel(parts, _techs, localizer, _channels);
        Drawers.SetPanelContent(CorePanels.Shop, Shop);
        Instruction = new InstructionPanelViewModel(explanations, Workbench.Highlight, _techs, _channels);
        Drawers.SetPanelContent(CorePanels.Instruction, Instruction);
        TechTree = new TechTreeViewModel(localizer, _techs, ChooseTech);
        Drawers.SetPanelContent(CorePanels.TechTree, TechTree);
        Instruction.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(InstructionPanelViewModel.TechId))
                TechTree.OnShown(Instruction.TechId);
            else if (e.PropertyName == nameof(InstructionPanelViewModel.NewTechs))
                TechTree.OnNew(Instruction.NewTechs);
        };
        Editor = new EditorViewModel(_channels, new AssemblyViewModel(_channels, localizer, parts));
        Drawers.SetPanelContent(CorePanels.Editor, Editor);
        Calculator = new CalculatorViewModel();
        Drawers.SetPanelContent(CorePanels.Calculator, Calculator);
        Datasheets = new DatasheetsViewModel(datasheets, new KnownParts(parts, _techs), parts, OpenDatasheet);
        OpcodeSheet = new OpcodeSheetViewModel(localizer, new KnownParts(parts, _techs), parts);
        Drawers.SetPanelContent(CorePanels.OpcodeSheet, OpcodeSheet);
        Console = new ConsoleViewModel(localizer);
        Drawers.SetPanelContent(CorePanels.Console, Console);
        ArduinoFace = new ArduinoFaceViewModel(sketches);
        Drawers.SetPanelContent(CorePanels.ArduinoMegaFace, ArduinoFace);
        Oscilloscope = new OscilloscopeViewModel(_channels, localizer);
        Drawers.SetPanelContent(CorePanels.OscilloscopeFace, Oscilloscope);
        Workbench.DatasheetRequested += OnDatasheetRequested;
        Workbench.Inventory.DatasheetRequested += OnDatasheetRequested;
        Shop.DatasheetRequested += OnDatasheetRequested;
        Instruction.DatasheetRequested += OnDatasheetRequested;
    }

    /// <summary>The Control panel, in the top drawer: the power switch and what the parts placed offer to operate by hand.</summary>
    public ControlPanelViewModel ControlPanel { get; }

    /// <summary>The Shop, beside the Inventory: what the unlocked techs make available, and their prices.</summary>
    public ShopViewModel Shop { get; }

    /// <summary>The Editor: the image the player writes in hex, which <em>A ROM full of instructions</em> opens.</summary>
    public EditorViewModel Editor { get; }

    /// <summary>The Calculator: bases, width, operations and flags; nothing it holds is kept.</summary>
    public CalculatorViewModel Calculator { get; }

    /// <summary>
    /// The Datasheets: the menu of the parts the player knows, and the panel of each part, one at most, which shows what the game
    /// draws from its data and what its mod wrote of it.
    /// </summary>
    public DatasheetsViewModel Datasheets { get; }

    /// <summary>The Opcode sheet: the instruction set of a processor the player knows, by mnemonic or as a grid.</summary>
    public OpcodeSheetViewModel OpcodeSheet { get; }

    /// <summary>The Console: what the Arduino Mega prints.</summary>
    public ConsoleViewModel Console { get; }

    /// <summary>The Arduino Mega's face, in the top drawer.</summary>
    public ArduinoFaceViewModel ArduinoFace { get; }

    /// <summary>The oscilloscope's face: its screen and everything that sets it.</summary>
    public OscilloscopeViewModel Oscilloscope { get; }

    /// <summary>The workbench on screen, in the centre.</summary>
    public WorkbenchViewModel Workbench { get; }

    /// <summary>The Instruction panel: the current tech's explanation and its hints.</summary>
    public InstructionPanelViewModel Instruction { get; }

    /// <summary>The Tech tree panel: every tech, its unlock conditions and its records; choosing one explains it.</summary>
    public TechTreeViewModel TechTree { get; }

    /// <summary>The four drawers and their panels; rearranged once, when a saved career comes back.</summary>
    [ObservableProperty]
    public partial DrawersViewModel Drawers { get; private set; }

    /// <summary>The name of the workbench on screen, in the top bar.</summary>
    public MessageText WorkbenchName { get; }

    /// <summary>
    /// The power switch of the workbench on screen: switching it sends <see cref="SetPower"/>, and it shows
    /// what the snapshots say once they have applied that command.
    /// </summary>
    public bool IsPowered
    {
        get => _isPowered;
        set
        {
            if (_isPowered == value)
                return;
            _powerCommandId = _channels.Send(id => new SetPower(id, value));
            SetProperty(ref _isPowered, value);
        }
    }

    /// <summary>Whether the workbench was switched on before, so that its seed can be replayed.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReplaySameSeedCommand))]
    public partial bool CanReplaySameSeed { get; private set; }

    /// <summary>The career's money.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInDebt))]
    public partial Money Money { get; set; }

    /// <summary>Whether the money is below zero, which the top bar shows in red.</summary>
    public bool IsInDebt => Money.Cents < 0;

    /// <summary>The money as the top bar shows it, formatted for the language.</summary>
    [ObservableProperty]
    public partial MessageText MoneyText { get; private set; }

    /// <summary>The achieved simulation speed, which the top bar shows while the computer cannot keep the one asked for.</summary>
    public AchievedSpeedViewModel AchievedSpeed { get; }

    /// <summary>
    /// "Tech unlocked" or "tech succeeded", or both in one message, at the top centre, one message after the other when a
    /// record announces several; <see cref="OpenAnnouncedTechCommand"/> opens the tech the message shown names, the one
    /// unlocked when it names both.
    /// </summary>
    public Notice Announcement { get; }

    /// <summary>Whether a click on the announcement shown opens a tech: not for a part burnt out. The view draws it as a link.</summary>
    public bool AnnouncementOpensTech => Announcement.IsShown && _announcedTech is not null;

    /// <summary>Why a command was refused, briefly.</summary>
    public Notice Refusal { get; }

    /// <summary>What an undo or a redo just took back or made again, for about two seconds.</summary>
    public Notice UndoNotice { get; }

    /// <summary>The shortcut of an undo, as the tooltip names it: Cmd+Z on macOS, Ctrl+Z elsewhere.</summary>
    public static string UndoShortcut { get; } = OperatingSystem.IsMacOS() ? "Cmd+Z" : "Ctrl+Z";

    /// <summary>The shortcut of a redo, as the tooltip names it; Ctrl+Y (Cmd+Y) does the same.</summary>
    public static string RedoShortcut { get; } = OperatingSystem.IsMacOS() ? "Cmd+Shift+Z" : "Ctrl+Shift+Z";

    /// <summary>Whether the workbench on screen has a change to its build to undo, as the last snapshot said.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    public partial bool CanUndo { get; private set; }

    /// <summary>Whether the workbench on screen has a change undone to redo, as the last snapshot said.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RedoCommand))]
    public partial bool CanRedo { get; private set; }

    /// <summary>The undo button's tooltip: its shortcut and the step it would take back (<c>Undo: place 74HC00 (Ctrl+Z)</c>).</summary>
    [ObservableProperty]
    public partial MessageText UndoTip { get; private set; }

    /// <summary>The redo button's tooltip: its shortcut and the step it would make again.</summary>
    [ObservableProperty]
    public partial MessageText RedoTip { get; private set; }

    /// <summary>
    /// A snapshot the frame loop hands on: the top bar's money, power and achieved speed, then the workbench and its
    /// Inventory, the Shop, the Instruction panel's trials and parts to place, the panels the unlocked techs open, the Editor, the Console and the faces of the instruments placed.
    /// </summary>
    public void OnSnapshot(Snapshot snapshot)
    {
        SendLayoutIfChanged();
        Money = snapshot.Career.Money;
        AchievedSpeed.OnSnapshot(snapshot);
        CanReplaySameSeed = snapshot.Seed != 0;
        if (snapshot.LastCommandId >= _powerCommandId && snapshot.IsPowered != _isPowered)
        {
            _isPowered = snapshot.IsPowered;
            OnPropertyChanged(nameof(IsPowered));
        }

        CopyPopup?.OnMoney(Money);
        Workbench.OnSnapshot(snapshot);
        ShowSteps(snapshot.Undo);
        Shop.Update(snapshot.Career);
        Instruction.Update(snapshot.Career);
        Instruction.OnTrials(snapshot.Trials);
        Instruction.OnPartsPlaced(snapshot.Topology.Parts);
        Instruction.OnTopology(snapshot.Topology);
        SendInstructionPanelIfChanged();
        Datasheets.Update(snapshot.Career);
        Datasheets.OnPartsPlaced(snapshot.Topology.Parts);
        OpcodeSheet.Update(snapshot.Career);
        OpcodeSheet.OnPartsPlaced(snapshot.Topology.Parts);
        SendOpcodeSheetPanelIfChanged();
        TechTree.Update(snapshot.Career);
        ShowPanelsOf(snapshot.Career);
        Editor.OnSnapshot(snapshot);
        ShowFacesOf(snapshot.Topology);
        Console.OnSnapshot(snapshot);
        ArduinoFace.OnSnapshot(snapshot);
        Oscilloscope.OnSnapshot(snapshot);
        ControlPanel.OnSnapshot(snapshot);
    }

    /// <summary>The undo and redo buttons and their tooltips, as the undo summary changes.</summary>
    private void ShowSteps(UndoSummary summary)
    {
        if (summary.Version == _undoVersion)
            return;
        _undoVersion = summary.Version;
        CanUndo = summary.CanUndo;
        CanRedo = summary.CanRedo;
        UndoTip.Dispose();
        UndoTip = TipOf(summary.NextUndo, undo: true);
        RedoTip.Dispose();
        RedoTip = TipOf(summary.NextRedo, undo: false);
    }

    private MessageText TipOf(UndoStepDescription? step, bool undo)
    {
        var shortcut = MessageArgument.Raw("shortcut", undo ? UndoShortcut : RedoShortcut);
        var message = step is null
            ? new Message(undo ? "core.ui.career.nothing-to-undo" : "core.ui.career.nothing-to-redo", shortcut)
            : new Message(undo ? "core.ui.career.undo" : "core.ui.career.redo", MessageArgument.Message("step", StepMessage(step)), shortcut);
        return new MessageText(_localizer, message);
    }

    /// <summary>What an undo step is, as a message to translate (<c>place 74HC00</c>).</summary>
    private static Message StepMessage(UndoStepDescription step) =>
        PartCalled.Of(step.Key, step.Arguments);

    /// <summary>Undoes the last change to the build of the workbench on screen; the shortcut repeats it as the key repeats.</summary>
    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => Workbench.Undo();

    /// <summary>Redoes the last change undone on the workbench on screen.</summary>
    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => Workbench.Redo();

    /// <summary>
    /// The popup offering to buy the copy an undo or a redo lacks, while one is open; <see langword="null"/> otherwise. The
    /// game's first modal popup: the view shows it above everything, Enter buys and Escape refuses.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCopyPopupOpen))]
    public partial CopyNeededViewModel? CopyPopup { get; private set; }

    /// <summary>Whether <see cref="CopyPopup"/> is open.</summary>
    public bool IsCopyPopupOpen => CopyPopup is not null;

    private void OpenCopyPopup(CopyNeeded needed)
    {
        CloseCopyPopup();
        var part = _parts.TryGet(needed.PartId, out var registered) ? registered.Data : null;
        CopyPopup = new CopyNeededViewModel(needed, part, _localizer, Money, BuyCopy, _ => CloseCopyPopup());
    }

    /// <summary>Buys the copy the popup offers: the undo or the redo is sent again, asking to buy what it lacks.</summary>
    private void BuyCopy(CopyNeededViewModel popup)
    {
        CloseCopyPopup();
        if (popup.Needed.Direction == UndoDirection.Undo)
            Workbench.Undo(buyMissing: true);
        else
            Workbench.Redo(buyMissing: true);
    }

    private void CloseCopyPopup()
    {
        CopyPopup?.Dispose();
        CopyPopup = null;
    }

    /// <summary>The panels each unlocked tech opens, as the career's summary changes; a panel the game does not know is left out.</summary>
    private void ShowPanelsOf(CareerSummary summary)
    {
        if (summary.Version == _careerVersion)
            return;
        _careerVersion = summary.Version;
        foreach (var techId in summary.UnlockedTechs)
        {
            if (!_techs.TryGet(techId, out var tech))
                continue;
            foreach (var panel in tech.Panels)
            {
                if (panel == CorePanels.EditorAssembly && Editor.Assembly is { } assembly)
                    assembly.IsOpen = true;
                if (Drawers.Knows(panel))
                    Drawers.MakeAvailable(panel);
            }
        }
    }

    /// <summary>The face of each instrument placed, which then makes it useful; one no copy of its instrument is placed for goes away.</summary>
    private void ShowFacesOf(Topology topology)
    {
        var placed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var part in topology.Parts)
        {
            if (CorePanels.Faces.TryGetValue(part.Part.PartId, out var face))
                placed.Add(face);
        }

        foreach (var face in CorePanels.Faces.Values)
        {
            if (placed.Contains(face))
                Drawers.MakeAvailable(face);
            else
                Drawers.MakeUnavailable(face);
        }
    }

    /// <summary>A tech chosen in the Tech tree or by its announcement: the Instruction panel shows its explanation, its tab brought to the front.</summary>
    private void ChooseTech(string techId)
    {
        Instruction.Choose(techId);
        Drawers.OpenPanel(CorePanels.Instruction);
    }

    /// <summary>
    /// The Datasheet menu, the context menu of a part wherever it appears, or a reference asked for the Datasheet of a part: its
    /// panel opens, one for each part, or is highlighted when already open. A part the player does not know has none.
    /// </summary>
    public void OpenDatasheet(string partId)
    {
        ArgumentNullException.ThrowIfNull(partId);
        if (!Datasheets.Knows(partId))
            return;
        Drawers.OpenDatasheet(partId);
    }

    private PanelDefinition? DefineDatasheet(string panelId) => Datasheets.Define(panelId);

    private object? DatasheetContent(string panelId) => CorePanels.PartOfDatasheet(panelId) is { } part ? Datasheets.Panel(part) : null;

    private void OnDatasheetsChanged(object? sender, EventArgs e) => Datasheets.SetOpen(Drawers.OpenDatasheets);

    private void OnDatasheetRequested(object? sender, string partId) => OpenDatasheet(partId);

    /// <summary>
    /// An event the frame loop hands on: a refusal shown briefly, a tech unlocked announced and marked as new, a tech succeeded announced, a hint's answer
    /// shown in the Instruction panel, a saved career's drawers and Instruction panel as it left them, a failed save told.
    /// </summary>
    public void OnEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case TechUnlocked unlocked:
                Instruction.OnTechUnlocked(unlocked.TechId);
                Workbench.OnEvent(gameEvent);
                break;
            case TechSucceeded succeeded:
                OnTechSucceeded(succeeded);
                break;
            case PartBurntOut burntOut:
                OnPartBurntOut(burntOut);
                Workbench.OnEvent(gameEvent);
                break;
            case HintGiven hint:
                Instruction.OnHintGiven(hint);
                break;
            case SourceAssembled assembled:
                Editor.Assembly?.OnEvent(assembled);
                break;
            case CareerOpened opened:
                OnCareerOpened(opened.DrawerLayout);
                if (opened.InstructionPanel is { } panel)
                    Instruction.Restore(panel);
                if (opened.OpcodeSheetPanel is { } opcodeSheet)
                    OpcodeSheet.Restore(opcodeSheet);
                break;
            case Undone undone:
                UndoNotice.Show(new Message("core.ui.career.undone", MessageArgument.Message("step", StepMessage(undone.Step))), NoticeKind.Undone);
                break;
            case CopyNeeded needed:
                OpenCopyPopup(needed);
                break;
            case Redone redone:
                UndoNotice.Show(new Message("core.ui.career.redone", MessageArgument.Message("step", StepMessage(redone.Step))), NoticeKind.Redone);
                break;
            case SaveFailed failed:
                Refusal.Show(new Message(failed.MessageKey, [.. failed.Arguments.Select(WorkbenchViewModel.ToMessageArgument)]));
                break;
            default:
                Workbench.OnEvent(gameEvent);
                break;
        }
    }

    /// <summary>A saved career came back: its drawers are arranged as it left them, or by default if it kept no layout.</summary>
    public void OnCareerOpened(DrawerLayout? layout)
    {
        if (layout is null)
            return;
        Drawers.LayoutChanged -= OnLayoutChanged;
        Drawers.DatasheetsChanged -= OnDatasheetsChanged;
        Drawers = Drawers.Rearranged(layout);
        Drawers.LayoutChanged += OnLayoutChanged;
        Drawers.DatasheetsChanged += OnDatasheetsChanged;
        Datasheets.SetOpen(Drawers.OpenDatasheets);
        _layoutChanged = false;
    }

    /// <summary>
    /// Sends the drawers' layout to be saved with the career if it changed since it was last sent: at most once a
    /// frame, however many steps a drawer is resized by.
    /// </summary>
    public void SendLayoutIfChanged()
    {
        if (!_layoutChanged)
            return;
        _layoutChanged = false;
        var layout = Drawers.ToLayout();
        _channels.Send(id => new SetDrawerLayout(id, layout));
    }

    /// <summary>Sends what the Instruction panel shows and marks to be saved with the career, if it changed since it was last sent.</summary>
    private void SendInstructionPanelIfChanged()
    {
        if (Instruction.TryTakeState(out var state))
            _channels.Send(id => new SetInstructionPanel(id, state));
    }

    /// <summary>Sends the processor and the reading of the Opcode sheet to be saved with the career, if they changed since last sent.</summary>
    private void SendOpcodeSheetPanelIfChanged()
    {
        if (OpcodeSheet.TryTakeState(out var state))
            _channels.Send(id => new SetOpcodeSheetPanel(id, state));
    }

    private void OnLayoutChanged(object? sender, EventArgs e) => _layoutChanged = true;

    /// <summary>
    /// The event of a tech unlocking, announced by its name; with the tech that succeeded by the same record, if any, in
    /// the same announcement.
    /// </summary>
    public void OnTechUnlocked(TechUnlocked unlocked)
    {
        ArgumentNullException.ThrowIfNull(unlocked);
        Announce(unlocked.TechId, unlocked.Succeeded is { } succeeded
            ? new Message("core.ui.career.tech-succeeded-and-unlocked",
                MessageArgument.Key("succeeded", succeeded.NameKey), MessageArgument.Key("unlocked", unlocked.NameKey))
            : new Message("core.ui.career.tech-unlocked", MessageArgument.Key("tech", unlocked.NameKey)));
    }

    /// <summary>
    /// The event of a part burning out, announced where "tech unlocked" is: what burnt, and why, never how to repair it. Several
    /// parts burnt at the same moment are announced one after the other. The announcement opens nothing when clicked.
    /// </summary>
    public void OnPartBurntOut(PartBurntOut burntOut)
    {
        ArgumentNullException.ThrowIfNull(burntOut);
        var part = MessageArgument.Message("part", PartCalled.Called(burntOut.Name, burntOut.PartNameKey));
        Announce(null, burntOut switch
        {
            { Cause: BurnOutCause.SupplyShortCircuit, ElementNameKey: { } supply } =>
                new Message("core.ui.career.supply-burnt-out-short-circuit", MessageArgument.Key("supply", supply)),
            { Cause: BurnOutCause.ShortCircuit or BurnOutCause.SupplyShortCircuit } => new Message("core.ui.career.part-burnt-out-short-circuit", part),
            { ElementNameKey: { } element } => new Message("core.ui.career.part-burnt-out-element", part, MessageArgument.Key("element", element)),
            _ => new Message("core.ui.career.part-burnt-out", part),
        });
    }

    /// <summary>The event of a tech succeeding, announced by its name where "tech unlocked" is.</summary>
    public void OnTechSucceeded(TechSucceeded succeeded)
    {
        ArgumentNullException.ThrowIfNull(succeeded);
        Announce(succeeded.TechId, new Message("core.ui.career.tech-succeeded", MessageArgument.Key("tech", succeeded.NameKey)));
    }

    /// <summary>
    /// The frame loop starts taking the events waiting. Those announced in one take come from one record, which can make
    /// several techs succeed: they show one after the other. A later take replaces what is shown, as it always did.
    /// </summary>
    public void BeginEvents() => _announcedThisTake = false;

    private void Announce(string? techId, Message message)
    {
        if (!_announcedThisTake)
        {
            _announcements.Clear();
            Announcement.Hide();
        }
        _announcedThisTake = true;
        _announcements.Enqueue((message, techId));
        if (!Announcement.IsShown)
            ShowNextAnnouncement();
    }

    private void ShowNextAnnouncement()
    {
        if (!_announcements.TryDequeue(out var next))
            return;
        _announcedTech = next.TechId;
        Announcement.Show(next.Message, next.TechId is null ? NoticeKind.Trouble : NoticeKind.News);
    }

    /// <summary>The tech announced opens in the Instruction panel, as if chosen in the Tech tree, and the announcement goes.</summary>
    [RelayCommand]
    private void OpenAnnouncedTech()
    {
        if (!Announcement.IsShown || _announcedTech is not { } tech)
            return;
        Announcement.Hide();
        ChooseTech(tech);
    }

    /// <summary>The event of a command refused by the game, with its reason.</summary>
    public void OnCommandRefused(Message reason) => Refusal.Show(reason);

    partial void OnMoneyChanged(Money value)
    {
        MoneyText.Dispose();
        MoneyText = MoneyMessage(value);
    }

    private MessageText MoneyMessage(Money money) =>
        new(_localizer, new Message("core.ui.career.money", MessageArgument.Money("amount", money)));

    /// <summary>Powers the workbench on again with the seed of its last run, switching it off first if it runs.</summary>
    [RelayCommand(CanExecute = nameof(CanReplaySameSeed))]
    private void ReplaySameSeed()
    {
        _channels.Send(id => new SetPower(id, On: false));
        _powerCommandId = _channels.Send(id => new SetPower(id, On: true, ReplaySameSeed: true));
        SetProperty(ref _isPowered, true, nameof(IsPowered));
    }

    /// <summary>Back to the main menu; the workbench is switched off, as quitting cuts the power.</summary>
    [RelayCommand]
    private void MainMenu()
    {
        SendLayoutIfChanged();
        SendInstructionPanelIfChanged();
        SendOpcodeSheetPanelIfChanged();
        IsPowered = false;
        Instruction.Dispose();
        Datasheets.Dispose();
        OpcodeSheet.Dispose();
        TechTree.Dispose();
        Console.Dispose();
        _mainMenu();
    }
}
