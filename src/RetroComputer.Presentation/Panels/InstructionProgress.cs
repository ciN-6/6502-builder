using CommunityToolkit.Mvvm.ComponentModel;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The current trial of one validation of the tech the Instruction panel shows. With no trial open it stands at 0,
/// whatever the reason: only a hint says why.
/// </summary>
public sealed partial class TrialProgressViewModel(string validationId, string name, int length, int progress) : ObservableObject
{
    /// <summary>The validation's id: <c>core.blink</c>.</summary>
    public string ValidationId { get; } = validationId;

    /// <summary>The validation's name in the player's language.</summary>
    public string Name { get; } = name;

    /// <summary>How many work units make a complete trial.</summary>
    public int Length { get; } = length;

    /// <summary>The open trial's work units so far; 0 while none is open.</summary>
    [ObservableProperty]
    public partial int Progress { get; internal set; } = progress;

    /// <summary>
    /// The validation's records, one per metric that has one, written in the player's language; none until a trial
    /// completes.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecord))]
    public partial IReadOnlyList<string> Records { get; internal set; } = [];

    /// <summary>Whether the validation has a record, which marks it as succeeded, for good, whatever its trial does.</summary>
    public bool HasRecord => Records.Count > 0;
}

/// <summary>One of the parts to place of the tech the Instruction panel shows.</summary>
public sealed partial class PartToPlaceViewModel(string partId, string name, int expected, int placed) : ObservableObject
{
    /// <summary>The part's id: <c>core.resistor-1k</c>.</summary>
    public string PartId { get; } = partId;

    /// <summary>The part's name in the player's language.</summary>
    public string Name { get; } = name;

    /// <summary>How many the main build should hold in all.</summary>
    public int Expected { get; } = expected;

    /// <summary>How many it holds now, wired right or not.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsComplete))]
    public partial int Placed { get; internal set; } = placed;

    /// <summary>Whether the main build holds as many as expected, or more.</summary>
    public bool IsComplete => Placed >= Expected;
}
