using System.Diagnostics.CodeAnalysis;

namespace RetroComputer.Game.Logic;

/// <summary>
/// The three channels between the view and the logic thread, as the view sees them: commands in, snapshots
/// and events out. <see cref="LogicThread"/> and <see cref="LogicLoop"/> implement it; a test of the view
/// gives one of its own.
/// </summary>
public interface ILogicChannels
{
    /// <summary>Queues a command, applied before the next slice.</summary>
    void Send(Command command);

    /// <summary>Asks for a snapshot, published at the end of the current slice.</summary>
    void RequestSnapshot();

    /// <summary>Takes the latest snapshot published since the last call, if any; it is the caller's until its next call.</summary>
    bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot);

    /// <summary>Takes the oldest event not yet taken, if any.</summary>
    bool TryTakeEvent([NotNullWhen(true)] out GameEvent? gameEvent);
}
