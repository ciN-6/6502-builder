using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The socket of a placed part in the Control panel, such as the programmer's: empty or holding a chip, named, and the two
/// buttons "Read chip → Editor" and "Write from Editor", which act on this part and no other. Nothing is checked ahead: the
/// logic thread refuses an empty socket, a chip that does not fit and a socket that is taken.
/// </summary>
public sealed partial class ControlSocketViewModel : ObservableObject, IDisposable
{
    private readonly ViewChannels _channels;
    private readonly Localizer _localizer;
    private readonly InventoryViewModel _inventory;
    private readonly Func<int> _nextPlacedId;

    internal ControlSocketViewModel(ViewChannels channels, Localizer localizer, int programmerId, InventoryViewModel inventory, Func<int> nextPlacedId)
    {
        _channels = channels;
        _localizer = localizer;
        _inventory = inventory;
        _nextPlacedId = nextPlacedId;
        ProgrammerId = programmerId;
        Status = new MessageText(localizer, new Message("core.ui.controls.socket.empty"));
    }

    /// <summary>The id of the placed part whose socket this is.</summary>
    public int ProgrammerId { get; }

    /// <summary>The id of the chip in the socket; <see langword="null"/> while it is empty.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChip), nameof(IsEmpty))]
    public partial int? ChipId { get; private set; }

    /// <summary>The name of the chip in the socket, translated; <see langword="null"/> while it is empty.</summary>
    [ObservableProperty]
    public partial MessageText? ChipName { get; private set; }

    /// <summary>What the socket holds: the chip's name, or that it is empty.</summary>
    [ObservableProperty]
    public partial MessageText Status { get; private set; }

    private string? _chipNameKey;
    private string? _chipName;

    /// <summary>Whether the socket holds a chip.</summary>
    public bool HasChip => ChipId is not null;

    /// <summary>Whether the socket is empty.</summary>
    public bool IsEmpty => ChipId is null;

    /// <summary>The build changed: which chip the socket holds now.</summary>
    internal void OnTopology(Topology topology)
    {
        TopologyPart? chip = null;
        foreach (var part in topology.Parts)
        {
            if (part.Part.Socket == ProgrammerId)
                chip = part;
        }

        ChipId = chip?.Part.Id;
        var nameKey = chip?.Data.NameKey;
        var name = chip?.Part.Name;
        if (nameKey == _chipNameKey && name == _chipName)
            return;
        (_chipNameKey, _chipName) = (nameKey, name);
        var (previousName, previousStatus) = (ChipName, Status);
        // The chip in the socket is called by its Name, as it is anywhere else; its model's name when it has none.
        ChipName = nameKey is null ? null : new MessageText(_localizer, PartCalled.Titled(name, nameKey));
        Status = new MessageText(_localizer, nameKey is null ? new Message("core.ui.controls.socket.empty") : PartCalled.Titled(name, nameKey));
        previousName?.Dispose();
        previousStatus.Dispose();
    }

    /// <summary>
    /// A click on the socket, or a drag from the Inventory let go on it, with a part in hand: puts it in the socket, out of the
    /// circuit, and empties the hand. Nothing happens with the hand empty or holding a wire or a part with two leads.
    /// </summary>
    /// <returns>Whether a part was put there, which the logic thread may still refuse.</returns>
    public bool PlaceInHand()
    {
        if (_inventory.InHand is not { Gesture: PartGesture.Whole } item)
            return false;
        var (partId, grade, placedId) = (item.PartId, item.Grade, _nextPlacedId());
        _channels.Send(id => new PlaceChipInProgrammer(id, placedId, partId, grade, ProgrammerId));
        _inventory.EmptyHand();
        return true;
    }

    /// <summary>"Read chip → Editor": the chip's bytes into the Editor's image.</summary>
    [RelayCommand]
    private void ReadChip() => _channels.Send(id => new ReadChipToEditor(id, ProgrammerId));

    /// <summary>"Write from Editor": the Editor's image into the chip.</summary>
    [RelayCommand]
    private void WriteChip() => _channels.Send(id => new WriteChipFromEditor(id, ProgrammerId));

    public void Dispose()
    {
        Status.Dispose();
        ChipName?.Dispose();
    }
}
