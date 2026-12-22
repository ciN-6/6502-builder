using CommunityToolkit.Mvvm.ComponentModel;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The progress of the tech the Instruction panel shows on one of its validations: the current trial, while a success
/// condition of the tech on it is unmet, and a mark and the records for each one met, even while another is still open. With no trial open it stands at 0,
/// whatever the reason: only a hint says why.
/// </summary>
public sealed partial class TrialProgressViewModel(string validationId, string name, int length, int progress) : ObservableObject
{
    /// <summary>The validation's key: <c>core.blink</c>, or its id and the values given to its parameters.</summary>
    public string ValidationId { get; } = validationId;

    /// <summary>The validation's name in the player's language.</summary>
    public string Name { get; } = name;

    /// <summary>How many work units make a complete trial.</summary>
    public int Length { get; } = length;

    /// <summary>The open trial's work units so far; 0 while none is open.</summary>
    [ObservableProperty]
    public partial int Progress { get; internal set; } = progress;

    /// <summary>
    /// The tech's records on the validation, one per metric that has one, written in the player's language; none until a
    /// success condition is met.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecord))]
    public partial IReadOnlyList<string> Records { get; internal set; } = [];

    /// <summary>Whether the tech has records on the validation.</summary>
    public bool HasRecord => Records.Count > 0;

    /// <summary>
    /// Whether some success condition of the tech on the validation is met, for good: marked, whatever the build does
    /// afterwards.
    /// </summary>
    [ObservableProperty]
    public partial bool IsMet { get; internal set; }

    /// <summary>Whether a trial is shown: some success condition of the tech on the validation is still unmet.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; internal set; } = true;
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
