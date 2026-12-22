// PROTOTYPE: Avalonia 12.2.1 has no TextOptions.TextRenderingMode property a style can set, only a static setter.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace RetroComputer.View.Prototype;

public sealed class Pixel
{
    public static readonly AttachedProperty<bool> SharpProperty = AvaloniaProperty.RegisterAttached<Pixel, Control, bool>("Sharp");

    static Pixel() => SharpProperty.Changed.AddClassHandler<Control>((control, e) =>
        TextOptions.SetTextRenderingMode(control, e.NewValue is true ? TextRenderingMode.Alias : TextRenderingMode.Unspecified));

    public static bool GetSharp(Control control) => control.GetValue(SharpProperty);
    public static void SetSharp(Control control, bool value) => control.SetValue(SharpProperty, value);
}
