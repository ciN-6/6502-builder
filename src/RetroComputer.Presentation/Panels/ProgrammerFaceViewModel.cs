using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The programmer's face: its socket, empty or holding a chip, named, and its two buttons, "Read chip → Editor" and
/// "Write from Editor", which send their commands for the first programmer placed. Nothing is checked ahead: the logic
/// thread refuses an empty socket.
/// </summary>
public sealed partial class ProgrammerFaceViewModel : ObservableObject, IDisposable
{
    private readonly ViewChannels _channels;
    private readonly Localizer _localizer;
    private long _topologyVersion = -1;

    /// <param name="channels">The three channels to the logic thread.</param>
    /// <param name="localizer">Translates the chip's name.</param>
    public ProgrammerFaceViewModel(ViewChannels channels, Localizer localizer)
    {
        _channels = channels;
        _localizer = localizer;
        Status = new MessageText(localizer, new Message("core.ui.face.programmer.none"));
    }

    /// <summary>The id of the programmer placed whose face this is; <see langword="null"/> while none is.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReadChipCommand), nameof(WriteChipCommand))]
    public partial int? ProgrammerId { get; private set; }

    /// <summary>The id of the chip in its socket; <see langword="null"/> while it is empty.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChip))]
    public partial int? ChipId { get; private set; }

    /// <summary>The key of the name of the chip in its socket, such as the 28C256's; <see langword="null"/> while it is empty.</summary>
    [ObservableProperty]
    public partial string? ChipNameKey { get; private set; }

    /// <summary>The name of the chip in its socket, translated; <see langword="null"/> while it is empty.</summary>
    [ObservableProperty]
    public partial MessageText? ChipName { get; private set; }

    /// <summary>Whether its socket holds a chip.</summary>
    public bool HasChip => ChipId is not null;

    /// <summary>What the socket holds, or that it is empty, or that no programmer is placed.</summary>
    [ObservableProperty]
    public partial MessageText Status { get; private set; }

    /// <summary>A snapshot: the first programmer placed and the chip its socket holds, read again when the build changes.</summary>
    public void OnSnapshot(Snapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var topology = snapshot.Topology;
        if (topology.Version == _topologyVersion)
            return;
        _topologyVersion = topology.Version;

        TopologyPart? programmer = null;
        TopologyPart? chip = null;
        foreach (var part in topology.Parts)
        {
            if (programmer is null && part.Data.Socket is not null)
                programmer = part;
        }
        foreach (var part in topology.Parts)
        {
            if (programmer is not null && part.Part.Socket == programmer.Part.Id)
                chip = part;
        }

        ProgrammerId = programmer?.Part.Id;
        ChipId = chip?.Part.Id;
        var nameKey = chip?.Data.NameKey;
        var message = programmer is null ? new Message("core.ui.face.programmer.none")
            : nameKey is null ? new Message("core.ui.face.programmer.empty")
            : new Message("core.ui.face.programmer.holds", MessageArgument.Key("part", nameKey));
        if (nameKey != ChipNameKey || message.Key != Status.Message.Key)
        {
            ChipNameKey = nameKey;
            ChipName?.Dispose();
            ChipName = nameKey is null ? null : new MessageText(_localizer, new Message(nameKey));
            Status.Dispose();
            Status = new MessageText(_localizer, message);
        }
    }

    /// <summary>"Read chip → Editor": the chip's bytes into the Editor's image.</summary>
    [RelayCommand(CanExecute = nameof(HasProgrammer))]
    private void ReadChip() => _channels.Send(id => new ReadChipToEditor(id, ProgrammerId!.Value));

    /// <summary>"Write from Editor": the Editor's image into the chip.</summary>
    [RelayCommand(CanExecute = nameof(HasProgrammer))]
    private void WriteChip() => _channels.Send(id => new WriteChipFromEditor(id, ProgrammerId!.Value));

    private bool HasProgrammer() => ProgrammerId is not null;

    public void Dispose()
    {
        Status.Dispose();
        ChipName?.Dispose();
    }
}
