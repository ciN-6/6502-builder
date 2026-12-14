using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game.Logic;

namespace RetroComputer.Presentation;

/// <summary>The channels of a screen with no logic thread behind it: commands go nowhere, nothing comes back.</summary>
internal sealed class NoLogic : ILogicChannels
{
    public static NoLogic Instance { get; } = new();

    public void Send(Command command) { }

    public void RequestSnapshot() { }

    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
    {
        snapshot = null;
        return false;
    }

    public bool TryTakeEvent([NotNullWhen(true)] out GameEvent? gameEvent)
    {
        gameEvent = null;
        return false;
    }
}
