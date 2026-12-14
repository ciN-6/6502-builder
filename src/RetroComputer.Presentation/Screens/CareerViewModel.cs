using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Localization;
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

    /// <param name="localizer">Translates the screen's texts.</param>
    /// <param name="mainMenu">Goes back to the main menu.</param>
    /// <param name="time">The clock notices go by; the system's unless a test passes its own.</param>
    /// <param name="channels">The three channels to the logic thread; until the game runs one, none, and commands go nowhere.</param>
    /// <param name="parts">The parts the game knows; none unless given.</param>
    /// <param name="log">The view's log; a new one unless given.</param>
    public CareerViewModel(
        Localizer localizer, Action mainMenu, TimeProvider? time = null,
        ILogicChannels? channels = null, PartRegistry? parts = null, ViewLog? log = null)
    {
        _localizer = localizer;
        _mainMenu = mainMenu;
        time ??= TimeProvider.System;

        Drawers = new DrawersViewModel(localizer, CorePanels.All);
        // What a career starts with; the other panels wait for the tech that opens them or the part that
        // makes them useful.
        foreach (var id in (string[])[CorePanels.Inventory, CorePanels.Shop, CorePanels.Tech, CorePanels.TechTree])
            Drawers.ShowPanel(id);

        WorkbenchName = new MessageText(localizer, new Message("core.ui.workbench.main-build"));
        MoneyText = MoneyMessage(Money);
        Announcement = new Notice(localizer, time, TimeSpan.FromSeconds(5));
        Refusal = new Notice(localizer, time, TimeSpan.FromSeconds(3));
        Workbench = new WorkbenchViewModel(channels ?? NoLogic.Instance, parts ?? new PartRegistry(), localizer, OnCommandRefused, log, OnTechUnlocked);
        Drawers.SetPanelContent(CorePanels.Inventory, Workbench.Inventory);
    }

    /// <summary>The workbench on screen, in the centre.</summary>
    public WorkbenchViewModel Workbench { get; }

    /// <summary>The four drawers and their panels.</summary>
    public DrawersViewModel Drawers { get; }

    /// <summary>The name of the workbench on screen, in the top bar.</summary>
    public MessageText WorkbenchName { get; }

    /// <summary>The power switch of the workbench on screen.</summary>
    [ObservableProperty]
    public partial bool IsPowered { get; set; }

    /// <summary>The current streak's work units so far, shown small in the top bar.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StreakFraction))]
    public partial int StreakProgress { get; set; }

    /// <summary>The work units the current validation's streak needs; 0 while none runs.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StreakFraction))]
    public partial int StreakLength { get; set; }

    /// <summary>How full the streak's bar is, from 0 to 1; empty while no validation runs.</summary>
    public double StreakFraction => StreakLength > 0 ? Math.Clamp((double)StreakProgress / StreakLength, 0, 1) : 0;

    /// <summary>The career's money.</summary>
    [ObservableProperty]
    public partial Money Money { get; set; }

    /// <summary>The money as the top bar shows it, formatted for the language.</summary>
    [ObservableProperty]
    public partial MessageText MoneyText { get; private set; }

    /// <summary>"Tech unlocked", at the top centre.</summary>
    public Notice Announcement { get; }

    /// <summary>Why a command was refused, briefly.</summary>
    public Notice Refusal { get; }

    /// <summary>The event of a tech unlocking, named by the key of its name.</summary>
    public void OnTechUnlocked(string techNameKey) =>
        Announcement.Show(new Message("core.ui.career.tech-unlocked", MessageArgument.Key("tech", techNameKey)));

    /// <summary>The event of a command refused by the game, with its reason.</summary>
    public void OnCommandRefused(Message reason) => Refusal.Show(reason);

    partial void OnMoneyChanged(Money value)
    {
        MoneyText.Dispose();
        MoneyText = MoneyMessage(value);
    }

    private MessageText MoneyMessage(Money money) =>
        new(_localizer, new Message("core.ui.career.money", MessageArgument.Number("amount", money.Cents / 100.0, 2)));

    [RelayCommand]
    private void MainMenu() => _mainMenu();

    /// <summary>The channels of a career with no logic thread behind it yet: commands go nowhere, nothing comes back.</summary>
    private sealed class NoLogic : ILogicChannels
    {
        public static NoLogic Instance { get; } = new();

        public void Send(Command command) { }

        public void RequestSnapshot() { }

        public bool TryTakeSnapshot([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Snapshot? snapshot)
        {
            snapshot = null;
            return false;
        }

        public bool TryTakeEvent([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out GameEvent? gameEvent)
        {
            gameEvent = null;
            return false;
        }
    }
}
