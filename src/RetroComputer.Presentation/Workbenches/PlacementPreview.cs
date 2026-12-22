using RetroComputer.Game;
using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// The part in the player's hand where it would land if they placed it now, in thousandths of an inch on the
/// workbench. It is not part of the build.
/// </summary>
/// <param name="Data">The part's data.</param>
/// <param name="Grade">The grade it would be placed at, if it has grades.</param>
/// <param name="PlacedId">The id it would take, which gives a wire its colour.</param>
/// <param name="Origin">Its origin (<see cref="IPainter"/>).</param>
/// <param name="Pins">Where each of its pins would be, or a wire's two ends.</param>
/// <param name="Holes">The holes it would go in, those already taken included.</param>
/// <param name="TakenHoles">Those of <paramref name="Holes"/> something else is already in.</param>
/// <param name="IsBlocked">Whether it cannot go there: a hole is taken, or its leads are too far apart.</param>
/// <param name="Carried">
/// For a part placed that is moved, what it carries along, each where it would land: the parts planted in a
/// breadboard's holes, the chip in the programmer's socket. Empty for a part in hand.
/// </param>
/// <param name="Orientation">Which way it would be turned around its origin.</param>
/// <param name="FirstPlugs">For a cable, where the plugs of its first end are or would be, plug 1 first; none for anything else.</param>
/// <param name="LastPlugs">For a cable, where the plugs of its other end would be once its first end is planted.</param>
/// <param name="Corners">For a wire or cable being bent, whether each of <paramref name="Pins"/> is a Corner; none for no Corner.</param>
public sealed record PlacementPreview(
    PartData Data, GradeData? Grade, int PlacedId, PaintPoint Origin, IReadOnlyList<PaintPoint> Pins,
    IReadOnlyList<PaintPoint> Holes, IReadOnlyList<PaintPoint> TakenHoles, bool IsBlocked,
    IReadOnlyList<PlacementPreview>? Carried = null, Orientation Orientation = Orientation.None,
    IReadOnlyList<PaintPoint>? FirstPlugs = null, IReadOnlyList<PaintPoint>? LastPlugs = null, IReadOnlyList<bool>? Corners = null)
{
    /// <summary>What the part carries along, each where it would land.</summary>
    public IReadOnlyList<PlacementPreview> CarriedParts => Carried ?? [];

    /// <summary>Whether it is drawn exactly as <paramref name="other"/> is.</summary>
    public bool LooksLike(PlacementPreview? other) =>
        other is not null && Data == other.Data && Grade == other.Grade && PlacedId == other.PlacedId && Origin == other.Origin && Orientation == other.Orientation
        && IsBlocked == other.IsBlocked
        && (FirstPlugs ?? []).SequenceEqual(other.FirstPlugs ?? []) && (LastPlugs ?? []).SequenceEqual(other.LastPlugs ?? []) && Pins.SequenceEqual(other.Pins) && (Corners ?? []).SequenceEqual(other.Corners ?? []) && Holes.SequenceEqual(other.Holes)
        && TakenHoles.SequenceEqual(other.TakenHoles) && CarriedParts.Count == other.CarriedParts.Count
        && CarriedParts.Zip(other.CarriedParts).All(pair => pair.First.LooksLike(pair.Second));
}
