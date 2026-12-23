using Avalonia.Controls;
using Avalonia.Controls.Templates;
using RetroComputer.Modding;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.View.Screens;

/// <summary>
/// One widget for each kind of control, the same for every part: it builds the template of the control's kind, so a widget
/// the kind does not use is never made.
/// </summary>
public sealed class ControlWidgets : IDataTemplate
{
    /// <summary>The list of positions a Grade opens.</summary>
    public IDataTemplate? Selector { get; set; }

    /// <summary>The switch.</summary>
    public IDataTemplate? Switch { get; set; }

    /// <summary>The button that is active while held.</summary>
    public IDataTemplate? PushButton { get; set; }

    /// <summary>The knob, with its position shown.</summary>
    public IDataTemplate? Knob { get; set; }

    public bool Match(object? data) => data is ControlViewModel;

    public Control? Build(object? param) => param is ControlViewModel control
        ? control.Kind switch
        {
            ControlKind.Selector => Selector?.Build(param),
            ControlKind.Switch => Switch?.Build(param),
            ControlKind.PushButton => PushButton?.Build(param),
            _ => Knob?.Build(param),
        }
        : null;
}
