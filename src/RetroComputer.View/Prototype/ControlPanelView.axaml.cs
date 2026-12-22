using Avalonia.Controls;

namespace RetroComputer.View.Prototype;

/// <summary>PROTOTYPE (#323): the mock's content, a stand-in for the Control panel's view model.</summary>
public sealed class ControlPanelMock;

public sealed partial class ControlPanelView : UserControl
{
    public ControlPanelView()
    {
        InitializeComponent();
        Switch.Toggled += on => SwitchState.Text = on ? "Marche" : "Arrêt";
        Dial.Turned += value => Value.Text = $"{value} %";
    }
}
