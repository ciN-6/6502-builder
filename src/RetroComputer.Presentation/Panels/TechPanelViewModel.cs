using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Explanations;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Tech panel: the explanation of the current tech, the last one unlocked unless the Tech tree chooses
/// another, read again when the language or a named value changes. Hovering one of its references highlights
/// the part or the pin it points at, on the workbench and in the Inventory.
/// </summary>
public sealed partial class TechPanelViewModel : ObservableObject, IDisposable
{
    private readonly TechExplanations? _explanations;
    private readonly Action<ReferenceTarget?>? _highlight;
    private TechExplanation? _explanation;

    /// <param name="explanations">The explanations of the mods loaded; with none, the panel shows none.</param>
    /// <param name="highlight">Highlights what a hovered reference points at, or nothing; nothing unless given.</param>
    public TechPanelViewModel(TechExplanations? explanations, Action<ReferenceTarget?>? highlight = null)
    {
        _explanations = explanations;
        _highlight = highlight;
    }

    /// <summary>The tech explained, or <see langword="null"/> before any tech unlocks.</summary>
    public string? TechId => _explanation?.TechId;

    /// <summary>Its explanation in the player's language, notified again when it is read again.</summary>
    public ExplanationDocument? Document => _explanation?.Document;

    /// <summary>The reference under the pointer, if any.</summary>
    [ObservableProperty]
    public partial ReferenceTarget? Hovered { get; private set; }

    /// <summary>A tech unlocked: its explanation is shown.</summary>
    public void OnTechUnlocked(string techId) => Show(techId);

    /// <summary>
    /// The career's summary: while no tech is shown, as when a career comes back with techs already unlocked,
    /// the last one unlocked in the tree's order is shown.
    /// </summary>
    public void Update(CareerSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        if (_explanation is not null || _explanations is null)
            return;

        string? last = null;
        foreach (var tech in _explanations.Techs)
        {
            if (summary.UnlockedTechs.Contains(tech))
                last = tech;
        }

        if (last is not null)
            Show(last);
    }

    /// <summary>Shows the explanation of <paramref name="techId"/>, as the Tech tree will when the player picks a tech.</summary>
    public void Show(string techId)
    {
        ArgumentNullException.ThrowIfNull(techId);
        if (_explanations is null || _explanation?.TechId == techId)
            return;

        Release();
        _explanation = new TechExplanation(_explanations, techId);
        _explanation.PropertyChanged += OnExplanationChanged;
        OnPropertyChanged(nameof(TechId));
        OnPropertyChanged(nameof(Document));
    }

    /// <summary>The pointer over a reference of the explanation, or over none.</summary>
    public void Hover(ReferenceTarget? target)
    {
        if (Hovered == target)
            return;
        Hovered = target;
        _highlight?.Invoke(target);
    }

    public void Dispose() => Release();

    private void Release()
    {
        if (_explanation is null)
            return;
        _explanation.PropertyChanged -= OnExplanationChanged;
        _explanation.Dispose();
        _explanation = null;
    }

    private void OnExplanationChanged(object? sender, PropertyChangedEventArgs e) => OnPropertyChanged(nameof(Document));
}
