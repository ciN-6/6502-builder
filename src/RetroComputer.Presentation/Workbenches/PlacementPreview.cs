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
public sealed record PlacementPreview(
    PartData Data, GradeData? Grade, int PlacedId, PaintPoint Origin, IReadOnlyList<PaintPoint> Pins,
    IReadOnlyList<PaintPoint> Holes, IReadOnlyList<PaintPoint> TakenHoles, bool IsBlocked)
{
    /// <summary>Whether it is drawn exactly as <paramref name="other"/> is.</summary>
    public bool LooksLike(PlacementPreview? other) =>
        other is not null && Data == other.Data && Grade == other.Grade && PlacedId == other.PlacedId && Origin == other.Origin
        && IsBlocked == other.IsBlocked && Pins.SequenceEqual(other.Pins) && Holes.SequenceEqual(other.Holes)
        && TakenHoles.SequenceEqual(other.TakenHoles);
}
