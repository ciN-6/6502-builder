using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;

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

    /// <summary>Seeds are 1, 2, 3… in the order of power-ons. Careers are saved to <paramref name="data"/>, if given.</summary>
    public LoopChannels(PartRegistry registry, Career? career, Func<Career>? newCareer = null, DataFolder? data = null, TechTree? techs = null,
        TimeProvider? time = null) =>
        _loop = new LogicLoop(registry, career, time, newSeed: () => ++_seed, techs: techs, newCareer: newCareer, data: data);

    /// <summary>The game quits: the commands sent are applied and the career played is saved.</summary>
    public void Quit() => _loop.Quit();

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
