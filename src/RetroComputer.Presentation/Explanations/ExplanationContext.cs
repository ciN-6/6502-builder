using RetroComputer.Game;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Explanations;

/// <summary>What an explanation is read against: the parts its references and figures name, the figure kinds, the named values and the localizer that formats them.</summary>
/// <param name="Parts">The parts loaded.</param>
/// <param name="FigureKinds">The figure kinds, by name.</param>
/// <param name="Values">The named values.</param>
/// <param name="Localizer">Formats values in the player's language.</param>
public sealed record ExplanationContext(
    PartRegistry Parts, IReadOnlyDictionary<string, IFigureKind> FigureKinds, NamedValues Values, Localizer Localizer)
{
    /// <summary>The context of the mods loaded.</summary>
    public static ExplanationContext Of(LoadedMods mods, Localizer localizer)
    {
        ArgumentNullException.ThrowIfNull(mods);
        return new(mods.Parts, mods.FigureKinds, mods.Values, localizer);
    }

    /// <summary>The assembler <c>asm</c> blocks are coloured with: the first part's, in the order of their ids, that has one; none otherwise.</summary>
    public IAssembler? Assembler => Parts.Parts.Select(part => part.Data.Assembler).FirstOrDefault(assembler => assembler is not null);

    /// <summary>The data of the part <paramref name="id"/>, or <see langword="null"/> for an unknown one.</summary>
    public PartData? FindPart(string id) => Parts.TryGet(id, out var part) ? part.Data : null;
}
