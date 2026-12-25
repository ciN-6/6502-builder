using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The section of the Control panel of one placed part that has a control: its name, numbered when several copies of the
/// part are placed, and a widget for each of its controls, or, when a face follows it, for each its front has.
/// </summary>
public sealed partial class ControlSectionViewModel : ObservableObject, IDisposable
{
    private readonly Localizer _localizer;
    private readonly Action<int?> _highlight;
    private readonly WorkbenchViewModel? _workbench;

    internal ControlSectionViewModel(
        ViewChannels channels, Localizer localizer, TopologyPart part, Action<int?> highlight, InventoryViewModel inventory, Func<int> nextPlacedId,
        WorkbenchViewModel? workbench = null, bool faced = false)
    {
        IsFaced = faced;
        _localizer = localizer;
        _highlight = highlight;
        _workbench = workbench;
        if (workbench is not null)
            workbench.PropertyChanged += OnWorkbenchChanged;
        PlacedId = part.Part.Id;
        PartId = part.Part.PartId;
        NameKey = part.Data.NameKey;
        var grade = part.Data.Grade(part.Part.Grade);
        // Where each control shown stands among the part's: its value is at that index.
        _indices = [.. Enumerable.Range(0, part.Data.Controls.Count).Where(index => !faced || part.Data.Controls[index].Bounds is not null)];
        Controls = [.. _indices.Select(index =>
        {
            var control = part.Data.Controls[index];
            var open = control.ValueCount;
            if (control.Kind == ControlKind.Selector && grade is not null)
                open = grade.OpenPositions(control.Id, open);
            return new ControlViewModel(channels, localizer, PlacedId, control, open, index < part.ControlValues.Length ? part.ControlValues[index] : control.InitialValue);
        })];
        Name = part.Part.Name;
        Title = new MessageText(localizer, PartCalled.Titled(Name, NameKey));
        if (part.Data.Socket is not null)
            Socket = new ControlSocketViewModel(channels, localizer, PlacedId, inventory, nextPlacedId);
    }

    private readonly int[] _indices;

    /// <summary>Whether it is the copy a face follows, which shows only the controls its front has.</summary>
    internal bool IsFaced { get; }

    /// <summary>The id of the placed part.</summary>
    public int PlacedId { get; }

    /// <summary>The part's id in its mod, never looked at by the panel's code: it only tells copies of one part apart.</summary>
    internal string PartId { get; }

    internal string NameKey { get; }

    /// <summary>The <b>Name</b> the player gave the part; <see langword="null"/> when it has none.</summary>
    public string? Name { get; private set; }

    /// <summary>
    /// The title in the frame's top line: the part's Name when it has one, the whole title; otherwise its model's name, then its
    /// number when several copies with no Name are placed.
    /// </summary>
    [ObservableProperty]
    public partial MessageText Title { get; private set; }

    /// <summary>Which copy of its part it is, from 1; <see langword="null"/> while it is the only one.</summary>
    public int? Number { get; private set; }

    /// <summary>One widget per control of the part, in the order its data declares them.</summary>
    public IReadOnlyList<ControlViewModel> Controls { get; }

    /// <summary>The part's socket for a chip, with its Read and Write buttons; <see langword="null"/> for a part that declares none.</summary>
    public ControlSocketViewModel? Socket { get; }

    /// <summary>The part's Name as the topology has it now, and the number it takes among the copies with no Name, if any.</summary>
    internal void Titled(string? name, int? number)
    {
        if (number == Number && name == Name)
            return;
        (Name, Number) = (name, number);
        var previous = Title;
        Title = new MessageText(_localizer, name is not null || number is null
            ? PartCalled.Titled(name, NameKey)
            : new Message("core.ui.controls.numbered", MessageArgument.Key("part", NameKey), MessageArgument.Number("number", number.Value)));
        previous.Dispose();
    }

    /// <summary>The Name being typed for this part by a double click on its title, while it is; <see langword="null"/> otherwise.</summary>
    public PartRenaming? Renaming =>
        _workbench?.Renaming is { Origin: RenameOrigin.ControlPanel } renaming && renaming.PlacedId == PlacedId ? renaming : null;

    /// <summary>A double click on the title: the title becomes a field to type the part's Name in.</summary>
    public void BeginRename() => _workbench?.BeginRename(PlacedId, RenameOrigin.ControlPanel);

    /// <summary>Enter in the field: gives the part the Name typed.</summary>
    public void CommitRename() => _workbench?.CommitRename();

    /// <summary>Escape in the field: nothing changes.</summary>
    public void CancelRename() => _workbench?.CancelRename();

    private void OnWorkbenchChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkbenchViewModel.Renaming))
            OnPropertyChanged(nameof(Renaming));
    }

    internal void OnSnapshot(Snapshot snapshot, TopologyPart part)
    {
        for (var i = 0; i < Controls.Count && _indices[i] < part.ControlValues.Length; i++)
            Controls[i].OnSnapshot(snapshot, part.ControlValues[_indices[i]]);
    }

    /// <summary>The pointer is over the section, or left it: its part is highlighted on the workbench.</summary>
    public void Point(bool over) => _highlight(over ? PlacedId : null);

    public void Dispose()
    {
        if (_workbench is not null)
            _workbench.PropertyChanged -= OnWorkbenchChanged;
        _highlight(null);
        Title.Dispose();
        Socket?.Dispose();
        foreach (var control in Controls)
            control.Dispose();
    }
}
