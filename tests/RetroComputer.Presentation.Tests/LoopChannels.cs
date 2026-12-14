using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game;
using RetroComputer.Game.Logic;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The three channels over a real <see cref="LogicLoop"/> run by hand: a slice runs each time a snapshot is
/// taken. Every command sent is recorded. Started on no career, a <see cref="NewCareer"/> makes one with
/// <paramref name="newCareer"/>.
/// </summary>
internal sealed class LoopChannels : ILogicChannels
{
    private readonly LogicLoop _loop;
    private ulong _seed;

    /// <summary>Seeds are 1, 2, 3… in the order of power-ons.</summary>
    public LoopChannels(PartRegistry registry, Career? career, Func<Career>? newCareer = null) =>
        _loop = new LogicLoop(registry, career, newSeed: () => ++_seed, newCareer: newCareer);

    /// <summary>How many snapshots were asked for.</summary>
    public int Requests { get; private set; }

    public List<Command> Sent { get; } = [];

    public void Send(Command command)
    {
        Sent.Add(command);
        _loop.Send(command);
    }

    public void RequestSnapshot()
    {
        Requests++;
        _loop.RequestSnapshot();
    }

    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
    {
        _loop.RunSlice();
        return _loop.TryTakeSnapshot(out snapshot);
    }

    public bool TryTakeEvent([NotNullWhen(true)] out GameEvent? gameEvent) => _loop.TryTakeEvent(out gameEvent);
}
