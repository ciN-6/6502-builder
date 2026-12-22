using Avalonia.Controls;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.View.Screens;

/// <summary>The Arduino Mega's face, in a drawer. PROTOTYPE (#324): built in code.</summary>
public sealed partial class ArduinoFaceView : UserControl
{
    public ArduinoFaceView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Rebuild();
        AttachedToVisualTree += (_, _) => Rebuild();
    }

    private void Rebuild()
    {
        if (DataContext is not ArduinoFaceViewModel face) return;
        Content = Prototype.ArduinoFace.Build(face);
        face.Pins.CollectionChanged -= OnPins;
        face.Pins.CollectionChanged += OnPins;
    }

    private void OnPins(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) =>
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (DataContext is ArduinoFaceViewModel face) Content = Prototype.ArduinoFace.Build(face);
        });
}
