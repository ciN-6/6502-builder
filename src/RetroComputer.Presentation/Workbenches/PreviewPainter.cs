using RetroComputer.Game;
using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// Draws a placement preview as the part will look once placed, the holes it goes in marked, and covered in
/// red when it cannot go there, its pins' names written once legible (<see cref="PinLabels"/>). A part's drawing that throws is written to the view's log, and from then on
/// the part is previewed as its package alone.
/// </summary>
public sealed class PreviewPainter(ViewLog log)
{
    private static readonly PaintColor Free = new(0x1E, 0x78, 0xE0);
    private static readonly PaintColor Blocked = new(0xE0, 0x30, 0x30);

    private readonly HashSet<string> _failed = [];

    /// <summary>Draws the preview on a painter in the workbench's coordinates, <paramref name="zoom"/> deciding whether pins' names are legible.</summary>
    /// <returns>Whether the part's drawing threw this time, so the caller draws again.</returns>
    public bool Draw(IPainter workbench, PlacementPreview preview, double zoom = 1)
    {
        var threw = DrawOne(workbench, preview, zoom);
        // What a part moved carries is drawn over it, as it lies over it in the build.
        foreach (var carried in preview.CarriedParts)
            threw |= DrawOne(workbench, carried, zoom);
        return threw;
    }

    private bool DrawOne(IPainter workbench, PlacementPreview preview, double zoom)
    {
        var threw = false;
        if (preview.Data.Package is WirePackage { Conductors: > 1 } cable)
        {
            if (preview.Pins.Count >= 2)
                PackagePainter.Cable(workbench, WireCurve.Through(preview.Pins, preview.Corners), preview.PlacedId, cable.Conductors, preview.FirstPlugs ?? [], preview.LastPlugs ?? []);
        }
        else if (preview.Data.Package is WirePackage)
            PackagePainter.Wire(workbench, preview.Pins, preview.PlacedId, preview.Corners);
        else
            threw = DrawPart(workbench, preview);

        PinLabels.Draw(workbench, preview.Data, preview.Origin, preview.Pins, preview.Orientation, zoom);

        if (preview.IsBlocked)
            Cover(workbench, preview);

        foreach (var hole in preview.Holes)
        {
            var taken = preview.TakenHoles.Contains(hole);
            workbench.Ellipse(hole, taken ? 44 : 30, taken ? 44 : 30, taken ? Blocked : null, new PaintStroke(taken ? Blocked : Free, 10));
        }

        return threw;
    }

    private bool DrawPart(IPainter workbench, PlacementPreview preview)
    {
        var data = preview.Data;
        var painter = new PartPainter(workbench, preview.Origin, preview.Pins, new int[data.Controls.Count], preview.Grade, orientation: preview.Orientation);
        var drawsItself = data.Drawing is not null && !_failed.Contains(data.Id);
        PackagePainter.Draw(painter, data, marked: !drawsItself);
        if (!drawsItself)
            return false;

        try
        {
            data.Drawing!.Draw(painter);
            return false;
        }
        catch (Exception exception)
        {
            _failed.Add(data.Id);
            log.Write(new PartDrawingFailed(data.ModId, data.Id, preview.PlacedId, exception));
            return true;
        }
    }

    private static void Cover(IPainter workbench, PlacementPreview preview)
    {
        if (preview.Data.Package is WirePackage or TwoLeadPackage)
        {
            // A cable being moved keeps its Bends: the whole path is covered.
            for (var i = 1; i < preview.Pins.Count; i++)
                workbench.Line(preview.Pins[i - 1], preview.Pins[i], new PaintStroke(Blocked.WithAlpha(0xB0), 60, RoundCaps: true));
            return;
        }

        var pins = preview.Pins.Select(pin => preview.Orientation.Unrotate(pin - preview.Origin)).ToList();
        var body = preview.Orientation.Rotate(PackageGeometry.Body(preview.Data, pins, preview.Grade?.Id));
        workbench.Rectangle(
            body with { X = body.X + preview.Origin.X, Y = body.Y + preview.Origin.Y },
            Blocked.WithAlpha(0x90), new PaintStroke(Blocked, 14), cornerRadius: 12);
    }
}
