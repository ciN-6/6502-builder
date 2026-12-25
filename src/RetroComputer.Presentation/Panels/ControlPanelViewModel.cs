using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Control panel: the power switch first, then one section for each placed part that has a control or a socket, in the
/// order the parts were placed. A part gets its section from what its data declares (<c>PartData.Controls</c>,
/// <c>PartData.Socket</c>), a mod's part included:
/// nothing here names a part. A part whose face sets it whole (<see cref="CorePanels.Faces"/>) keeps here only the controls
/// its front has on the workbench.
/// </summary>
public sealed class ControlPanelViewModel : ObservableObject, IDisposable
{
    private readonly ViewChannels _channels;
    private readonly Localizer _localizer;
    private readonly Func<bool> _isPowered;
    private readonly Action<bool> _setPowered;
    private readonly Action<int?> _highlight;
    private readonly InventoryViewModel _inventory;
    private readonly Func<int> _nextPlacedId;
    private readonly WorkbenchViewModel? _workbench;
    private long _topologyVersion = -1;

    /// <param name="channels">The three channels to the logic thread.</param>
    /// <param name="localizer">Translates the names.</param>
    /// <param name="isPowered">Whether the workbench is powered, as the top bar's switch says.</param>
    /// <param name="setPowered">Switches the workbench, as the top bar's switch does.</param>
    /// <param name="highlight">Highlights a placed part on the workbench while its section is pointed at.</param>
    /// <param name="inventory">Whose hand a socket takes its chip from.</param>
    /// <param name="nextPlacedId">Gives the id of a part a socket places.</param>
    /// <param name="workbench">The workbench on screen, where a double click on a section's title renames its part; none, nothing is renamed here.</param>
    public ControlPanelViewModel(
        ViewChannels channels, Localizer localizer, Func<bool> isPowered, Action<bool> setPowered, Action<int?> highlight,
        InventoryViewModel inventory, Func<int> nextPlacedId, WorkbenchViewModel? workbench = null)
    {
        _workbench = workbench;
        _channels = channels;
        _localizer = localizer;
        _isPowered = isPowered;
        _setPowered = setPowered;
        _highlight = highlight;
        _inventory = inventory;
        _nextPlacedId = nextPlacedId;
    }

    /// <summary>The power switch, the same as the top bar's: both show the state of the workbench.</summary>
    public bool IsPowered
    {
        get => _isPowered();
        set => _setPowered(value);
    }

    /// <summary>The top bar's switch changed: this one shows it too.</summary>
    internal void OnPowerChanged() => OnPropertyChanged(nameof(IsPowered));

    /// <summary>The sections after the power switch, in the order the parts were placed.</summary>
    public ObservableCollection<ControlSectionViewModel> Sections { get; } = [];

    /// <summary>A snapshot: sections follow the parts placed when the build changes, and their values follow every one.</summary>
    public void OnSnapshot(Snapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var topology = snapshot.Topology;
        var changed = topology.Version != _topologyVersion;
        _topologyVersion = topology.Version;

        var wanted = topology.Parts
            .Where(part => part.Standing == PartStanding.Installed && (part.Data.Controls.Count > 0 || part.Data.Socket is not null))
            .OrderBy(part => part.Part.Id)
            .ToList();
        // The copy of an instrument its face follows: the face sets all of it, so here only what its front has.
        var faced = topology.Parts
            .Where(part => part.Standing == PartStanding.Installed && CorePanels.Faces.ContainsKey(part.Part.PartId))
            .GroupBy(part => part.Part.PartId)
            .Select(copies => copies.Min(part => part.Part.Id))
            .ToHashSet();

        if (changed)
        {
            Synchronize(wanted, faced);
            Retitle(wanted);
            foreach (var section in Sections)
                section.Socket?.OnTopology(topology);
        }
        foreach (var part in wanted)
        {
            var section = Sections.FirstOrDefault(section => section.PlacedId == part.Part.Id);
            section?.OnSnapshot(snapshot, part);
        }
    }

    private void Synchronize(List<TopologyPart> wanted, HashSet<int> faced)
    {
        for (var i = Sections.Count - 1; i >= 0; i--)
        {
            // Gone, or now the copy a face follows, or no longer: its section is made again.
            if (wanted.All(part => part.Part.Id != Sections[i].PlacedId) || faced.Contains(Sections[i].PlacedId) != Sections[i].IsFaced)
            {
                Sections[i].Dispose();
                Sections.RemoveAt(i);
            }
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            var existing = Sections.FirstOrDefault(section => section.PlacedId == wanted[i].Part.Id);
            if (existing is null)
                Sections.Insert(i, new ControlSectionViewModel(_channels, _localizer, wanted[i], _highlight, _inventory, _nextPlacedId, _workbench, faced.Contains(wanted[i].Part.Id)));
            else if (Sections.IndexOf(existing) != i)
                Sections.Move(Sections.IndexOf(existing), i);
        }
    }

    /// <summary>
    /// Titles every section: a part with a Name is titled by it alone; those with none are told apart by a number only when
    /// several copies of the part have none.
    /// </summary>
    private void Retitle(List<TopologyPart> wanted)
    {
        var names = wanted.ToDictionary(part => part.Part.Id, part => part.Part.Name);
        foreach (var named in Sections.Where(section => names.GetValueOrDefault(section.PlacedId) is not null))
            named.Titled(names[named.PlacedId], null);
        foreach (var group in Sections.Where(section => names.GetValueOrDefault(section.PlacedId) is null).GroupBy(section => section.PartId))
        {
            var count = group.Count();
            var number = 1;
            foreach (var section in group)
                section.Titled(null, count > 1 ? number++ : null);
        }
    }

    public void Dispose()
    {
        foreach (var section in Sections)
            section.Dispose();
    }
}
