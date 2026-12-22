using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace RetroComputer.View.Prototype;

/// <summary>PROTOTYPE (#323): the mock's content, a stand-in for the Control panel's view model.</summary>
public sealed class ControlPanelMock;

public sealed partial class ControlPanelView : UserControl
{
    private static readonly string[] Positions = ["3.3 V", "OFF", "5 V"];
    private int _position = 2;

    public ControlPanelView()
    {
        InitializeComponent();
        Switch.Toggled += on => SwitchState.Text = on ? "Marche" : "Arrêt";
        Dial.Turned += value => Value.Text = $"{value} %";
        var joined = Joined();
        foreach (var button in joined)
            button.Click += (_, _) =>
            {
                foreach (var other in joined) other.IsChecked = other == button;
            };
        Previous.Click += (_, _) => Position.Text = Positions[_position = Math.Max(0, _position - 1)];
        Next.Click += (_, _) => Position.Text = Positions[_position = Math.Min(2, _position + 1)];
    }

    private List<ToggleButton> Joined()
    {
        var section = (HeaderedContentControl)Sections.Children[1];
        var panel = (Panel)section.Content!;
        return ((WrapPanel)panel.Children[1]).Children.OfType<ToggleButton>().ToList();
    }
}
