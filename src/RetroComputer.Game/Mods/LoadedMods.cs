using RetroComputer.Modding;

namespace RetroComputer.Game.Mods;

/// <summary>What the mod loader made of a folder of mods: the mods loaded, those refused, and the content they hold together.</summary>
/// <param name="Mods">The mods loaded, in load order: dependencies first, then by id. Their language files and explanations are read in this order too.</param>
/// <param name="Refused">The mods refused, by id, and why.</param>
/// <param name="Conflicts">Each id that a mod loaded later took over from another, in load order.</param>
/// <param name="Parts">Every part, the last mod loaded winning a conflict.</param>
/// <param name="Techs">The tech tree and the validations, the last mod loaded winning a conflict.</param>
/// <param name="FigureKinds">The kinds of figure explanations may draw, by name, the last mod loaded winning a conflict.</param>
/// <param name="Values">The named values: those the mods' classes add, then the data of every part and tech.</param>
public sealed record LoadedMods(
    IReadOnlyList<ModManifest> Mods,
    IReadOnlyList<RefusedMod> Refused,
    IReadOnlyList<ModConflict> Conflicts,
    PartRegistry Parts,
    TechTree Techs,
    IReadOnlyDictionary<string, IFigureKind> FigureKinds,
    NamedValues Values);

/// <summary>A mod the loader refused: none of its content is loaded.</summary>
/// <param name="Mod">The mod.</param>
/// <param name="Reason">Why.</param>
/// <param name="Other">The id of the dependency at fault, for a refusal due to one.</param>
public sealed record RefusedMod(ModManifest Mod, ModRefusal Reason, string? Other = null);

/// <summary>Why a mod was refused.</summary>
public enum ModRefusal
{
    /// <summary>It was built against another major version of the contract, or a newer minor one.</summary>
    ContractVersion,

    /// <summary>A mod it depends on is not there.</summary>
    MissingDependency,

    /// <summary>A mod it depends on was refused.</summary>
    RefusedDependency,
}

/// <summary>Two mods gave content with the same id: the one loaded last won.</summary>
/// <param name="Content">What kind of content.</param>
/// <param name="Id">Its id.</param>
/// <param name="Overridden">The id of the mod whose content was replaced.</param>
/// <param name="Winner">The id of the mod loaded later, whose content stays.</param>
public sealed record ModConflict(ModContent Content, string Id, string Overridden, string Winner);

/// <summary>A kind of content a mod gives.</summary>
public enum ModContent
{
    /// <summary>A part, from <c>parts/*.json</c>.</summary>
    Part,

    /// <summary>A tech, from <c>techs/*.json</c>.</summary>
    Tech,

    /// <summary>A kind of figure, from a mod's class.</summary>
    FigureKind,

    /// <summary>A validation, from a mod's class.</summary>
    Validation,
}
