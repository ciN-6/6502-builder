namespace RetroComputer.Game;

/// <summary>A surface where the player places parts; what stands on it is a build.</summary>
public sealed class Workbench
{
    /// <summary>What stands on it.</summary>
    public Build Build { get; } = new();

    /// <summary>
    /// The seed of its last power-on, kept so that the same run can be replayed, across a reload too;
    /// <see langword="null"/> until it is first switched on.
    /// </summary>
    public ulong? LastSeed { get; internal set; }
}
