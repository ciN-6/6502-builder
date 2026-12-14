namespace RetroComputer.Game.Mods;

/// <summary>What a mod's <c>mod.json</c> says of it.</summary>
/// <param name="Id">Its id, the prefix of every id and key it adds: <c>core</c>.</param>
/// <param name="Version">Its own version.</param>
/// <param name="Contract">The version of the contract it was built against.</param>
/// <param name="Dependencies">The ids of the mods it needs, loaded before it.</param>
/// <param name="Assembly">The file name of its assembly in its folder, or <see langword="null"/> for a mod of data only.</param>
/// <param name="Folder">Its folder.</param>
/// <param name="Class">The full name of its class in its assembly, an <see cref="RetroComputer.Modding.IModClass"/>, or <see langword="null"/> for a mod with none.</param>
public sealed record ModManifest(
    string Id, Version Version, Version Contract, IReadOnlyList<string> Dependencies, string? Assembly, string Folder, string? Class = null)
{
    /// <summary>The name of a mod's description file, at the root of its folder.</summary>
    public const string FileName = "mod.json";
}
