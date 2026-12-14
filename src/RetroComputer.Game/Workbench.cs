namespace RetroComputer.Game;

/// <summary>A surface where the player places parts; what stands on it is a build.</summary>
public sealed class Workbench
{
    /// <summary>What stands on it.</summary>
    public Build Build { get; } = new();
}
