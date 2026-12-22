// PROTOTYPE, to throw away (#324): the faces in the palette, the Arduino Mega and the Programmer's section.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using static RetroComputer.View.Prototype.Make;

namespace RetroComputer.View.Prototype;

public static class ArduinoFace
{
    /// <summary>Demonstration levels, not the reading: the bus lines and the grounds are read, the other pins are not.</summary>
    private static PinLevelShown Demo(int pin) => pin switch
    {
        2 or 3 => PinLevelShown.High,
        >= 22 and <= 53 => pin * 7 % 5 < 2 ? PinLevelShown.Low : PinLevelShown.High,
        74 or 79 or 80 or 84 or 85 => PinLevelShown.Low,
        _ => PinLevelShown.NotRead,
    };

    /// <summary>The title and its 2 px rule, then a content that takes all the height left.</summary>
    private static DockPanel Section(string text, Control content)
    {
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var title = Pix(text);
        DockPanel.SetDock(title, Dock.Left);
        head.Children.Add(title);
        head.Children.Add(new Border { Height = 2, Margin = new Thickness(8, 0, 0, 0), Background = Brush("EdgeBrush"), VerticalAlignment = VerticalAlignment.Center });
        DockPanel.SetDock(head, Dock.Top);
        var section = new DockPanel();
        section.Children.Add(head);
        section.Children.Add(content);
        return section;
    }

    private static Control Cell(FacePin pin)
    {
        // The light before its name, so that it cannot be taken for the next pin's.
        var cell = Row(6, new Lamp(Demo(pin.Number)), Mono(pin.Name, size: 12));
        cell.Width = 56;
        cell.Height = 16;
        cell.Margin = new Thickness(0, 0, 10, 4);
        return cell;
    }

    public static Control Build(ArduinoFaceViewModel face)
    {
        var cells = new WrapPanel();
        // Digital pin 0 is part pin 54: put it before pin 1.
        cells.Children.AddRange(face.Pins.OrderBy(pin => pin.Number == 54 ? 0 : pin.Number).Select(Cell));
        var pins = Section("Broches", new ScrollViewer { Content = cells });
        var sketch = Section(T("core.ui.face.arduino-mega.sketch"), new Border
        {
            Background = Brush("WellBrush"),
            Padding = new Thickness(8, 6),
            Child = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = new SelectableTextBlock { Text = face.Sketch, FontFamily = (FontFamily)Application.Current!.Resources["MonospaceFont"]!, FontSize = 12 },
            },
        });
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("5*,3*"), ColumnSpacing = 14 };
        Grid.SetColumn(sketch, 1);
        grid.Children.Add(pins);
        grid.Children.Add(sketch);
        return grid;
    }
}

/// <summary>The Programmer's section: the ZIF socket in outline, its contacts as small squares, the chip a framed block.</summary>
public sealed class ProgrammerSection : ContentControl
{
    public static readonly StyledProperty<bool> HoldsProperty = AvaloniaProperty.Register<ProgrammerSection, bool>(nameof(Holds));
    public static readonly StyledProperty<int> NumberProperty = AvaloniaProperty.Register<ProgrammerSection, int>(nameof(Number), 1);

    public ProgrammerSection()
    {
        Width = 250;
        Margin = new Thickness(0, 0, 14, 8);
        VerticalAlignment = VerticalAlignment.Top;
        AttachedToVisualTree += (_, _) => Rebuild();
    }

    public bool Holds { get => GetValue(HoldsProperty); set => SetValue(HoldsProperty, value); }
    public int Number { get => GetValue(NumberProperty); set => SetValue(NumberProperty, value); }

    private static StackPanel Contacts()
    {
        var row = Row(8);
        row.Children.AddRange(Enumerable.Range(0, 14).Select(_ => new Border { Width = 6, Height = 6, Background = Brush("LineBrush") }));
        return row;
    }

    private void Rebuild()
    {
        // The chip's reference, the first word of its name: what a socket has room for.
        var chip = Pix(T("core.part.at28c256").Split(' ', ',')[0]);
        chip.HorizontalAlignment = HorizontalAlignment.Center;
        var held = new Border
        {
            Height = 30, BorderThickness = new Thickness(Holds ? 2 : 0), BorderBrush = Brush("TextBrush"),
            Child = Holds ? chip : null,
        };
        var socket = new Border
        {
            BorderThickness = new Thickness(2), BorderBrush = Brush("LineBrush"), Padding = new Thickness(10, 6),
            HorizontalAlignment = HorizontalAlignment.Left, Child = Column(5, Contacts(), held, Contacts()),
        };
        var status = Holds
            ? T("core.ui.face.programmer.holds", MessageArgument.Key("part", "core.part.at28c256"))
            : "Socket vide : glissez-y une puce.";
        var text = Mono(status, Brush("MutedBrush"), 12);
        text.MinHeight = 32;
        var buttons = Column(4,
            new Button { Content = T("core.ui.face.programmer.read"), HorizontalAlignment = HorizontalAlignment.Left },
            new Button { Content = T("core.ui.face.programmer.write"), HorizontalAlignment = HorizontalAlignment.Left });
        var section = new HeaderedContentControl { Header = $"Programmeur {Number}", Content = Column(6, socket, text, buttons) };
        section.Classes.Add("section");
        section.Margin = default;
        Content = section;
    }
}
