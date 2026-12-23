using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>Where the player began renaming a part, which is where the field to type in is shown.</summary>
public enum RenameOrigin
{
    /// <summary>On the workbench: the context menu's "Rename" or F2, a field over the part.</summary>
    Workbench,

    /// <summary>In the Control panel: a double click on its section's title, a field in its place.</summary>
    ControlPanel,
}

/// <summary>
/// The <b>Name</b> being typed for a placed part: what the field holds, until Enter gives the part that Name
/// (<see cref="WorkbenchViewModel.CommitRename"/>) or Escape drops it (<see cref="WorkbenchViewModel.CancelRename"/>).
/// </summary>
/// <param name="PlacedId">The part's id in the build.</param>
/// <param name="Origin">Where the gesture began.</param>
/// <param name="Initial">The part's Name as it was, or nothing.</param>
public sealed partial class PartRenaming(int placedId, RenameOrigin origin, string initial) : ObservableObject
{
    /// <summary>The part's id in the build.</summary>
    public int PlacedId { get; } = placedId;

    /// <summary>Where the gesture began.</summary>
    public RenameOrigin Origin { get; } = origin;

    /// <summary>How many characters the field takes.</summary>
    public int MaxLength => PartNames.MaxLength;

    /// <summary>What the field holds.</summary>
    [ObservableProperty]
    public partial string Text { get; set; } = initial;
}
