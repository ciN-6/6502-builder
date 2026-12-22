// PROTOTYPE, to throw away (#324): small builders for the views written in code, and the three-state level light.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.View.Prototype;

public static class Make
{
    public static IBrush Brush(string role) => (IBrush)Application.Current!.Resources[role]!;

    public static string T(string key, params MessageArgument[] arguments)
    {
        using var text = new MessageText(((App)Application.Current!).Localizer, new Message(key, arguments));
        return text.Text;
    }

    /// <summary>Text in the pixel font. Without a brush it takes its parent's colour.</summary>
    public static TextBlock Pix(string text, IBrush? brush = null, int size = 16)
    {
        var block = new TextBlock { Text = text, FontFamily = (FontFamily)Application.Current!.Resources["PixelFont"]!, FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        if (brush is not null) block.Foreground = brush;
        Pixel.SetSharp(block, true);
        return block;
    }

    /// <summary>Text that is read, in JetBrains Mono.</summary>
    public static TextBlock Mono(string text, IBrush? brush = null, int size = 14)
    {
        var block = new TextBlock { Text = text, FontFamily = (FontFamily)Application.Current!.Resources["MonospaceFont"]!, FontSize = size, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        if (brush is not null) block.Foreground = brush;
        return block;
    }

    public static StackPanel Row(double spacing, params Control[] children)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
        panel.Children.AddRange(children);
        return panel;
    }

    public static StackPanel Column(double spacing, params Control[] children)
    {
        var panel = new StackPanel { Spacing = spacing };
        panel.Children.AddRange(children);
        return panel;
    }
}

public enum PinLevelShown { High, Low, NotRead }

/// <summary>The three levels of a pin, told apart by shape: filled square, hollow square, small dot.</summary>
public sealed class Lamp : Control
{
    private readonly PinLevelShown _level;

    public Lamp(PinLevelShown level)
    {
        _level = level;
        Width = Height = 10;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public override void Render(DrawingContext context)
    {
        switch (_level)
        {
            case PinLevelShown.High:
                context.FillRectangle(Brush("AccentBrush"), new Rect(0, 0, 10, 10));
                break;
            case PinLevelShown.Low:
                var line = Brush("TextBrush");
                context.FillRectangle(line, new Rect(0, 0, 10, 2));
                context.FillRectangle(line, new Rect(0, 8, 10, 2));
                context.FillRectangle(line, new Rect(0, 2, 2, 6));
                context.FillRectangle(line, new Rect(8, 2, 2, 6));
                break;
            default:
                context.FillRectangle(Brush("MutedBrush"), new Rect(3, 3, 4, 4));
                break;
        }
    }

    private static IBrush Brush(string role) => Make.Brush(role);
}

/// <summary>A frame and its legend: the frame's top line crosses the legend's first line.</summary>
public sealed class LegendPanel : Panel
{
    /// <summary>Where the frame's line crosses the legend: the middle of its first line at 32 px.</summary>
    private const int Line = 16;

    protected override Size MeasureOverride(Size availableSize)
    {
        var (frame, title) = ((Border)Children[0], Children[1]);
        title.Measure(availableSize);
        // The legend's first line sits on the frame's line, the rest hangs inside.
        frame.Padding = new Thickness(20, title.DesiredSize.Height - Line + 12, 20, 16);
        frame.Measure(availableSize);
        return new Size(frame.DesiredSize.Width, frame.DesiredSize.Height + Line);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var title = Children[1];
        Children[0].Arrange(new Rect(0, Line, finalSize.Width, finalSize.Height - Line));
        title.Arrange(new Rect(0, 0, finalSize.Width, title.DesiredSize.Height));
        return finalSize;
    }
}
