using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace RetroComputer.View.Look;

/// <summary>
/// A button that is active while it is held: <see cref="PressCommand"/> runs when the pointer goes down on it and
/// <see cref="ReleaseCommand"/> runs once, whichever way the hold ends: the pointer let go, the pointer's capture taken
/// by something else, or the button gone from the screen (another tab in front, the drawer folded, the panel removed).
/// It looks like any other button.
/// </summary>
public sealed class HoldButton : Button
{
    public static readonly StyledProperty<ICommand?> PressCommandProperty = AvaloniaProperty.Register<HoldButton, ICommand?>(nameof(PressCommand));
    public static readonly StyledProperty<ICommand?> ReleaseCommandProperty = AvaloniaProperty.Register<HoldButton, ICommand?>(nameof(ReleaseCommand));

    private bool _isHeld;

    protected override Type StyleKeyOverride => typeof(Button);

    /// <summary>What runs when the pointer goes down on the button.</summary>
    public ICommand? PressCommand
    {
        get => GetValue(PressCommandProperty);
        set => SetValue(PressCommandProperty, value);
    }

    /// <summary>What runs, once, when the hold ends.</summary>
    public ICommand? ReleaseCommand
    {
        get => GetValue(ReleaseCommandProperty);
        set => SetValue(ReleaseCommandProperty, value);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!_isHeld && IsPressed)
        {
            _isHeld = true;
            PressCommand?.Execute(null);
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        Release();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        Release();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Release();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property.Name == nameof(IsEffectivelyVisible) && change.NewValue is false)
            Release();
    }

    private void Release()
    {
        if (!_isHeld)
            return;
        _isHeld = false;
        ReleaseCommand?.Execute(null);
    }
}
