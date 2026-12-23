using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The section of the Control panel of one placed part that has a control: its name, numbered when several copies of the
/// part are placed, and a widget for each of its controls.
/// </summary>
public sealed partial class ControlSectionViewModel : ObservableObject, IDisposable
{
    private readonly Localizer _localizer;
    private readonly Action<int?> _highlight;

    internal ControlSectionViewModel(ViewChannels channels, Localizer localizer, TopologyPart part, Action<int?> highlight, InventoryViewModel inventory, Func<int> nextPlacedId)
    {
        _localizer = localizer;
        _highlight = highlight;
        PlacedId = part.Part.Id;
        PartId = part.Part.PartId;
        NameKey = part.Data.NameKey;
        var grade = part.Data.Grade(part.Part.Grade);
        Controls = [.. part.Data.Controls.Select((control, index) =>
        {
            var open = control.ValueCount;
            if (control.Kind == ControlKind.Selector && grade is not null)
                open = grade.OpenPositions(control.Id, open);
            return new ControlViewModel(channels, localizer, PlacedId, control, open, index < part.ControlValues.Length ? part.ControlValues[index] : control.InitialValue);
        })];
        Title = new MessageText(localizer, new Message(NameKey));
        if (part.Data.Socket is not null)
            Socket = new ControlSocketViewModel(channels, localizer, PlacedId, inventory, nextPlacedId);
    }

    /// <summary>The id of the placed part.</summary>
    public int PlacedId { get; }

    /// <summary>The part's id in its mod, never looked at by the panel's code: it only tells copies of one part apart.</summary>
    internal string PartId { get; }

    internal string NameKey { get; }

    /// <summary>The title in the frame's top line: the part's name, then its number when several copies are placed.</summary>
    [ObservableProperty]
    public partial MessageText Title { get; private set; }

    /// <summary>Which copy of its part it is, from 1; <see langword="null"/> while it is the only one.</summary>
    public int? Number { get; private set; }

    /// <summary>One widget per control of the part, in the order its data declares them.</summary>
    public IReadOnlyList<ControlViewModel> Controls { get; }

    /// <summary>The part's socket for a chip, with its Read and Write buttons; <see langword="null"/> for a part that declares none.</summary>
    public ControlSocketViewModel? Socket { get; }

    internal void Numbered(int? number)
    {
        if (number == Number)
            return;
        Number = number;
        var previous = Title;
        Title = new MessageText(_localizer, number is null
            ? new Message(NameKey)
            : new Message("core.ui.controls.numbered", MessageArgument.Key("part", NameKey), MessageArgument.Number("number", number.Value)));
        previous.Dispose();
    }

    internal void OnSnapshot(Snapshot snapshot, TopologyPart part)
    {
        for (var i = 0; i < Controls.Count && i < part.ControlValues.Length; i++)
            Controls[i].OnSnapshot(snapshot, part.ControlValues[i]);
    }

    /// <summary>The pointer is over the section, or left it: its part is highlighted on the workbench.</summary>
    public void Point(bool over) => _highlight(over ? PlacedId : null);

    public void Dispose()
    {
        _highlight(null);
        Title.Dispose();
        Socket?.Dispose();
        foreach (var control in Controls)
            control.Dispose();
    }
}
