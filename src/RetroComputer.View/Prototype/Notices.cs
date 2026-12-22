// PROTOTYPE, to throw away (#324): the notices (announcement, refusal, undo) as boxes over the workbench.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using RetroComputer.Presentation.Screens;
using static RetroComputer.View.Prototype.Make;

namespace RetroComputer.View.Prototype;

/// <summary>Announcement at the top centre, refusal in the centre, undo at the bottom centre: 2 px frame, icon at the left.</summary>
public sealed class NoticesView : Panel
{
    private CareerViewModel? _career;
    private string _drawn = "";

    public NoticesView()
    {
        DataContextChanged += (_, _) => Watch();
        AttachedToVisualTree += (_, _) => Watch();
    }

    private void Watch()
    {
        if (DataContext is not CareerViewModel career || career == _career) return;
        _career = career;
        foreach (var notice in new[] { career.Announcement, career.Refusal, career.UndoNotice })
            notice.PropertyChanged += (_, _) => Refresh();
        Refresh();
    }

    private void Refresh()
    {
        var career = _career!;
        // A notice shown again with the same words keeps its box, and the pointer's hover with it.
        var key = $"{career.Announcement.Text?.Text}|{career.Refusal.Text?.Text}|{career.UndoNotice.Text?.Text}";
        if (key == _drawn) return;
        _drawn = key;
        Children.Clear();
        if (career.Announcement.Text is { } announced) Children.Add(Announcement(announced.Text));
        if (career.Refusal.Text is { } refusal)
            Children.Add(Box("RefusalBrush", "RefusalEdgeBrush", "alert", "RefusalEdgeBrush", Mono(refusal.Text), VerticalAlignment.Center));
        if (career.UndoNotice.Text is { } undone)
            Children.Add(Box("PanelBrush", "LineBrush", "undo", "TextBrush", Mono(undone.Text), VerticalAlignment.Bottom));
    }

    private static Border Box(string back, string edge, string glyph, string ink, Control text, VerticalAlignment at)
    {
        var icon = new Icon { Kind = glyph, Foreground = Brush(ink), VerticalAlignment = VerticalAlignment.Center };
        return new Border
        {
            Background = Brush(back), BorderBrush = Brush(edge), BorderThickness = new Thickness(2), Padding = new Thickness(12, 8),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = at, Margin = new Thickness(12), Child = Row(10, icon, text),
        };
    }

    /// <summary>Clickable, and it shows it: the tech's name underlined, an arrow after it, inverted under the pointer.</summary>
    private Border Announcement(string message)
    {
        var text = Mono("");
        text.FontWeight = FontWeight.Bold;
        var name = _career!.TechTree.Techs[1].Name;
        var at = message.IndexOf(name, StringComparison.Ordinal);
        text.Inlines = [];
        if (at < 0) text.Inlines.Add(new Run(message));
        else
        {
            text.Inlines.Add(new Run(message[..at]));
            text.Inlines.Add(new Run(name) { TextDecorations = TextDecorations.Underline });
            text.Inlines.Add(new Run(message[(at + name.Length)..]));
        }

        var box = Box("AnnouncementBrush", "NewsEdgeBrush", "news", "NewsEdgeBrush", Row(10, text, Pix("►")), VerticalAlignment.Top);
        var row = (StackPanel)box.Child!;
        var icon = (Icon)row.Children[0];
        void Light(bool on)
        {
            box.Background = Brush(on ? "NewsEdgeBrush" : "AnnouncementBrush");
            TextElement.SetForeground(row, Brush(on ? "InkBrush" : "TextBrush"));
            icon.Foreground = Brush(on ? "InkBrush" : "NewsEdgeBrush");
        }

        box.Cursor = new Cursor(StandardCursorType.Hand);
        box.PointerEntered += (_, _) => Light(true);
        box.PointerExited += (_, _) => Light(false);
        box.PointerPressed += (_, _) => _career.OpenAnnouncedTechCommand.Execute(null);
        return box;
    }
}
