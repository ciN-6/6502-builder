using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game.Logic;

namespace RetroComputer.Presentation;

/// <summary>
/// The three channels as the view models share them: every command the view sends, whichever screen or
/// panel sends it, takes the next number of one numbering, so a snapshot's <see cref="Snapshot.LastCommandId"/>
/// says how far all of them were applied.
/// </summary>
public sealed class ViewChannels : ILogicChannels
{
    private readonly ILogicChannels _channels;
    private long _nextCommandId = 1;

    public ViewChannels(ILogicChannels channels)
    {
        ArgumentNullException.ThrowIfNull(channels);
        _channels = channels;
    }

    /// <summary>The number of the last command sent; 0 before any.</summary>
    public long LastCommandId => _nextCommandId - 1;

    /// <summary>Sends a command made with the next number, and returns that number.</summary>
    public long Send(Func<long, Command> command)
    {
        var id = _nextCommandId++;
        _channels.Send(command(id));
        return id;
    }

    /// <summary>Sends a command numbered already; it must be the next number.</summary>
    void ILogicChannels.Send(Command command)
    {
        if (command.Id != _nextCommandId)
            throw new ArgumentException($"The next command is number {_nextCommandId}, not {command.Id}.", nameof(command));
        Send(_ => command);
    }

    public void RequestSnapshot() => _channels.RequestSnapshot();

    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot) => _channels.TryTakeSnapshot(out snapshot);

    public bool TryTakeEvent([NotNullWhen(true)] out GameEvent? gameEvent) => _channels.TryTakeEvent(out gameEvent);

    /// <summary>The channels given, numbered by the view models sharing them if they are already, else on their own.</summary>
    public static ViewChannels Of(ILogicChannels channels) => channels as ViewChannels ?? new ViewChannels(channels);
}
