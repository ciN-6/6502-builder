using System.Reflection;
using System.Runtime.Loader;
using RetroComputer.Modding;

namespace RetroComputer.Game.Mods;

/// <summary>
/// The load context of one mod's assemblies. The contract always comes from the game's own context, so
/// there is one chip interface type for the game and every mod; the assemblies of the mods it depends on
/// come from theirs; anything else from the mod's folder, or else the game's. Never unloaded.
/// </summary>
internal sealed class ModLoadContext(ModManifest mod, IReadOnlyList<Assembly> dependencies)
    : AssemblyLoadContext($"mod:{mod.Id}", isCollectible: false)
{
    private static readonly Assembly Contract = typeof(IChip).Assembly;

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (AssemblyName.ReferenceMatchesDefinition(assemblyName, Contract.GetName()))
            return Contract;

        foreach (var dependency in dependencies)
        {
            if (AssemblyName.ReferenceMatchesDefinition(assemblyName, dependency.GetName()))
                return dependency;
        }

        var path = Path.Combine(mod.Folder, assemblyName.Name + ".dll");
        return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
    }
}
