using RetroComputer.Game.Mods;
using RetroComputer.Modding;

namespace RetroComputer.Integration.Tests;

/// <summary>The mods beside the tests, the core mod among them, as the real mod loader loads them: once, since assemblies are never unloaded.</summary>
internal static class CoreMod
{
    /// <summary>The folder of mods the build copies the core mod into.</summary>
    public static string Folder { get; } = Path.Combine(AppContext.BaseDirectory, "mods");

    private static readonly Lazy<LoadedMods> Mods = new(() => ModLoader.Load(Folder));

    public static LoadedMods Loaded => Mods.Value;

    /// <summary>
    /// The validations of the mods, one of each id, to build another tree with a test's own techs: the loaded tree lists one
    /// with parameters once for each set of values its techs ask for.
    /// </summary>
    public static IEnumerable<IValidation> Validations => Loaded.Techs.Validations.Select(instance => instance.Validation).DistinctBy(validation => validation.Id);
}
