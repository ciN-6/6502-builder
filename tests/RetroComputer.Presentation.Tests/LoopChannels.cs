using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game;
using RetroComputer.Game.Logic;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The three channels over a real <see cref="LogicLoop"/> run by hand: a slice runs each time a snapshot is
/// taken. Every command sent is recorded.
/// </summary>
internal sealed class LoopChannels(PartRegistry registry, Career career) : ILogicChannels
{
    private readonly LogicLoop _loop = new(registry, career, newSeed: () => 1);

    public List<Command> Sent { get; } = [];

    public void Send(Command command)
    {
        Sent.Add(command);
        _loop.Send(command);
    }

    public void RequestSnapshot() => _loop.RequestSnapshot();

    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
    {
        _loop.RunSlice();
        return _loop.TryTakeSnapshot(out snapshot);
    }

    public bool TryTakeEvent([NotNullWhen(true)] out GameEvent? gameEvent) => _loop.TryTakeEvent(out gameEvent);
}
