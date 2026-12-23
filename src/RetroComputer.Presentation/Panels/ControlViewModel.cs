using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// One <see cref="Control"/> of a placed part, as the Control panel shows it: one widget per <see cref="ControlKind"/>, the
/// same for every part. Operating it sends the same <see cref="SetControl"/> as operating it on the workbench, and its
/// <see cref="Value"/> follows the snapshots, so the two places always show the same value.
/// </summary>
public sealed partial class ControlViewModel : ObservableObject, IDisposable
{
    private readonly ViewChannels _channels;
    private readonly int _placedId;
    private long _commandId;
    private bool _isHeld;
    private double _exact;

    internal ControlViewModel(ViewChannels channels, Localizer localizer, int placedId, ControlData data, int open, int value)
    {
        _channels = channels;
        _placedId = placedId;
        Data = data;
        OpenValues = open;
        _value = value;
        Name = new MessageText(localizer, new Message(data.NameKey));
        if (data.Kind == ControlKind.Selector)
            Positions = [.. Enumerable.Range(0, open).Select(index => new ControlPosition(this, index, new MessageText(localizer, new Message(data.PositionKeys[index]))))];
    }

    /// <summary>What the part declares.</summary>
    public ControlData Data { get; }

    /// <summary>The control's id within its part.</summary>
    public string Id => Data.Id;

    public ControlKind Kind => Data.Kind;

    public bool IsSelector => Kind == ControlKind.Selector;

    public bool IsSwitch => Kind == ControlKind.Switch;

    public bool IsPushButton => Kind == ControlKind.PushButton;

    public bool IsKnob => Kind == ControlKind.Knob;

    /// <summary>The control's name, translated.</summary>
    public MessageText Name { get; }

    /// <summary>How many values the player can set: a selector's open positions at its part's Grade, a knob's positions, two otherwise.</summary>
    public int OpenValues { get; }

    /// <summary>The value at a knob's far stop.</summary>
    public int LastValue => Math.Max(OpenValues - 1, 1);

    /// <summary>A selector's open positions, in order; empty for the other kinds.</summary>
    public IReadOnlyList<ControlPosition> Positions { get; } = [];

    private int _value;

    /// <summary>The value it is set to: the position, 0 or 1, or the knob's position.</summary>
    public int Value
    {
        get => _value;
        private set
        {
            if (SetProperty(ref _value, value))
                OnPropertyChanged(nameof(IsOn));
        }
    }

    /// <summary>Whether a switch is on, or a push-button held. Setting a switch's flips it.</summary>
    public bool IsOn
    {
        get => Value == 1;
        set
        {
            if (IsSwitch && value != IsOn)
                Flip();
        }
    }

    /// <summary>Takes the value a snapshot says, unless a command sent since is still on its way.</summary>
    internal void OnSnapshot(Snapshot snapshot, int value)
    {
        if (snapshot.LastCommandId >= _commandId)
            Value = value;
    }

    /// <summary>A selector turned to one of its open positions.</summary>
    public void Select(int position)
    {
        if (!IsSelector || position < 0 || position >= OpenValues)
            return;
        Set(position);
    }

    /// <summary>A switch flipped.</summary>
    public void Flip()
    {
        if (IsSwitch)
            Set(1 - Value);
    }

    /// <summary>A push-button pressed; it stays on until <see cref="Release"/>.</summary>
    [RelayCommand]
    public void Press()
    {
        if (!IsPushButton || _isHeld)
            return;
        _isHeld = true;
        Set(1);
    }

    /// <summary>
    /// A push-button let go, whatever the way: the pointer released, the pointer's capture lost, or the panel gone from
    /// screen while it was held. Does nothing when it is not held.
    /// </summary>
    [RelayCommand]
    public void Release()
    {
        if (!_isHeld)
            return;
        _isHeld = false;
        Set(0);
    }

    /// <summary>A knob taken, to be turned by <see cref="Turn"/>.</summary>
    public void TakeKnob() => _exact = Value;

    /// <summary>
    /// A knob turned by a drag of <paramref name="pixels"/> of the screen, up or to the right positive, as on the workbench:
    /// <see cref="WorkbenchViewModel.KnobDegreesPerPixel"/> degrees a pixel, finer with Shift. It stops at its two ends.
    /// </summary>
    public void Turn(double pixels, bool fine = false)
    {
        if (!IsKnob)
            return;
        _exact = Math.Clamp(_exact + pixels * (fine ? WorkbenchViewModel.KnobFineDegreesPerPixel : WorkbenchViewModel.KnobDegreesPerPixel), 0, OpenValues - 1);
        var value = (int)Math.Round(_exact, MidpointRounding.AwayFromZero);
        if (value != Value)
            Set(value);
    }

    private void Set(int value)
    {
        _commandId = _channels.Send(id => new SetControl(id, _placedId, Data.Id, value));
        Value = value;
    }

    public void Dispose()
    {
        // Its part is gone: nothing is left to let go of.
        _isHeld = false;
        Name.Dispose();
        foreach (var position in Positions)
            position.Name.Dispose();
    }
}

/// <summary>One open position of a selector.</summary>
public sealed partial class ControlPosition : ObservableObject
{
    internal ControlPosition(ControlViewModel owner, int index, MessageText name)
    {
        Owner = owner;
        Index = index;
        Name = name;
        owner.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ControlViewModel.Value))
                OnPropertyChanged(nameof(IsSelected));
        };
    }

    /// <summary>The selector.</summary>
    public ControlViewModel Owner { get; }

    /// <summary>Its value.</summary>
    public int Index { get; }

    /// <summary>Its translated name.</summary>
    public MessageText Name { get; }

    /// <summary>Whether the selector is set to it.</summary>
    public bool IsSelected => Owner.Value == Index;

    /// <summary>Sets the selector to it.</summary>
    [RelayCommand]
    public void Choose() => Owner.Select(Index);
}
