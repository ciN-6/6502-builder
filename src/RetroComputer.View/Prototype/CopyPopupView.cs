// PROTOTYPE, to throw away (#324): the modal popup that offers to buy a missing copy, a 2 px frame with its title in the top line.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using RetroComputer.Presentation.Screens;
using static RetroComputer.View.Prototype.Make;

namespace RetroComputer.View.Prototype;

public sealed class CopyPopupView : Panel
{
    private CareerViewModel? _career;

    public CopyPopupView()
    {
        AttachedToVisualTree += (_, _) => { Look.Changed += Refresh; Watch(); };
        DetachedFromVisualTree += (_, _) => Look.Changed -= Refresh;
        DataContextChanged += (_, _) => Watch();
        // Over a dimmed screen, which it blocks.
        Background = new SolidColorBrush(Color.Parse("#B0000000"));
        IsVisible = false;
    }

    private void Watch()
    {
        if (DataContext is not CareerViewModel career || career == _career) return;
        _career = career;
        career.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(CareerViewModel.CopyPopup)) Refresh(); };
        Refresh();
    }

    private static Button Choice(string key, string label, System.Windows.Input.ICommand command)
    {
        var cap = Pix(key);
        var keycap = new Border { BorderThickness = new Thickness(0, 0, 0, 2), Child = cap, [!Border.BorderBrushProperty] = cap[!TextBlock.ForegroundProperty] };
        return new Button { Content = Row(10, Pix(label), keycap), Command = command, Padding = new Thickness(10, 5) };
    }

    private void Refresh()
    {
        var shown = Look.Popup ?? _career?.CopyPopup;
        Children.Clear();
        IsVisible = shown is not null;
        if (shown is not { } popup) return;

        var copy = Column(3, Pix(popup.Part.Text, Brush("AccentBrush")));
        if (popup.Grade is { } grade) copy.Children.Add(Mono(grade.Text));
        copy.Children.Add(Mono(popup.Price.Text));
        var rows = Column(12, Mono(popup.Prompt.Text), copy);
        if (popup.Reason is { } reason)
        {
            var icon = new Icon { Kind = "alert", VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 8, 0) };
            DockPanel.SetDock(icon, Dock.Left);
            var why = new DockPanel();
            why.Children.Add(icon);
            why.Children.Add(Mono(reason.Text));
            TextElement.SetForeground(why, Brush("DebtBrush"));
            rows.Children.Add(why);
        }

        var buy = Choice("Entrée", popup.BuyLabel.Text, popup.BuyCommand);
        buy.Classes.Add("buy");
        var buttons = Row(10, Choice("Échap", popup.RefuseLabel.Text, popup.RefuseCommand), buy);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        rows.Children.Add(buttons);

        var frame = new Border { Background = Brush("PanelBrush"), BorderBrush = Brush("LineBrush"), BorderThickness = new Thickness(2), Child = rows };
        var heading = Pix(popup.Title.Text, size: 32);
        heading.TextWrapping = TextWrapping.Wrap;
        var title = new Border
        {
            Background = Brush("PanelBrush"), Padding = new Thickness(8, 0), Margin = new Thickness(18, 0),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = heading,
        };
        var legend = new LegendPanel { Width = 600, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        legend.Children.Add(frame);
        legend.Children.Add(title);
        Children.Add(legend);
    }
}
