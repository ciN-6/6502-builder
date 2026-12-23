using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Look;

namespace RetroComputer.View.Screens;

/// <summary>
/// The main menu: its three pages walked with the arrows, Enter and Escape, or with the pointer, which puts the arrow on the
/// row under it. The keys are taken from the window, so no control needs the focus.
/// </summary>
public sealed partial class MainMenuView : UserControl
{
    /// <summary>
    /// Four colours of a Palette, by its identifier, for the swatch of the Palette option: the accent, the link, the success and
    /// the trouble frame. They are the Palette's own, not those of the one shown.
    /// </summary>
    public static readonly FuncValueConverter<string?, IReadOnlyList<IBrush>> Swatches = new(id =>
    {
        if (id is null)
            return new List<IBrush>();
        var colors = PaletteColors.Of(id);
        return new List<PaletteRole> { PaletteRole.Accent, PaletteRole.Link, PaletteRole.Success, PaletteRole.TroubleFrame }
            .Select(role => (IBrush)new SolidColorBrush(colors[role])).ToList();
    });

    private TopLevel? _top;

    public MainMenuView()
    {
        InitializeComponent();
        AddHandler(Button.ClickEvent, OnRowClick);
        AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Bubble, handledEventsToo: true);
        AttachedToVisualTree += (_, _) =>
        {
            _top = TopLevel.GetTopLevel(this);
            if (_top is not null)
                _top.KeyDown += OnKeyDown;
        };
        DetachedFromVisualTree += (_, _) =>
        {
            if (_top is not null)
                _top.KeyDown -= OnKeyDown;
            _top = null;
        };
    }

    private MainMenuViewModel? Menu => DataContext as MainMenuViewModel;

    private static MenuRowViewModel? RowOf(object? source) =>
        (source as Visual)?.FindAncestorOfType<MenuRowButton>(includeSelf: true)?.DataContext as MenuRowViewModel;

    private void OnRowClick(object? sender, RoutedEventArgs e)
    {
        if (RowOf(e.Source) is { } row)
        {
            Menu?.Select(row);
            row.Activate();
        }
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (RowOf(e.Source) is { } row)
            Menu?.Select(row);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (Menu is not { } menu)
            return;
        switch (e.Key)
        {
            case Key.Down:
                menu.MoveSelection(1);
                break;
            case Key.Up:
                menu.MoveSelection(-1);
                break;
            case Key.Enter or Key.Space:
                menu.ActivateSelected();
                break;
            case Key.Escape:
                menu.Back();
                break;
            default:
                return;
        }

        e.Handled = true;
        // The arrow may be on a career the list has to scroll to.
        Dispatcher.UIThread.Post(() =>
        {
            foreach (var button in this.GetVisualDescendants().OfType<MenuRowButton>())
                if (button.DataContext is MenuRowViewModel { IsSelected: true })
                    button.BringIntoView();
        });
    }
}
