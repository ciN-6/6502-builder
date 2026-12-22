using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// Draws a build: each part's package, then the part's own drawing over it and its pins' names once legible
/// (<see cref="PinLabels"/>), the mark of a burnt-out part (<see cref="BurnOutPainter"/>) between them, then the wires. A part's
/// drawing that throws is written to the view's log, and from then on its part is drawn as its package
/// alone; nothing else stops.
/// </summary>
public sealed class BuildPainter(ViewLog log)
{
    private readonly HashSet<int> _failed = [];

    /// <summary>Draws the build on a painter in the workbench's coordinates.</summary>
    /// <param name="workbench">The painter, in the workbench's coordinates.</param>
    /// <param name="layout">Where everything of the build lies.</param>
    /// <param name="zoom">How close the player looks, which decides whether pins' names are legible.</param>
    /// <returns>
    /// Whether a part's drawing threw this time: what it drew before throwing may be on the painter, so the
    /// caller draws again, and the part is then drawn as its package alone.
    /// </returns>
    public bool Draw(IPainter workbench, WorkbenchLayout layout, double zoom = 1)
    {
        var threw = false;
        foreach (var part in layout.Parts)
        {
            var data = part.Part.Data;
            var painter = new PartPainter(workbench, part.Origin, part.Pins, part.Part.ControlValues, data.Grade(part.Part.Part.Grade), orientation: part.Orientation,
                burntElements: part.Part.BurntElements);
            var id = part.Part.Part.Id;
            var drawsItself = data.Drawing is not null && !_failed.Contains(id);
            PackagePainter.Draw(painter, data, marked: !drawsItself);
            if (drawsItself)
            {
                try
                {
                    data.Drawing!.Draw(painter);
                }
                catch (Exception exception)
                {
                    _failed.Add(id);
                    log.Write(new PartDrawingFailed(data.ModId, data.Id, id, exception));
                    threw = true;
                }
            }

            if (part.Part.IsBurnt)
            {
                // The mark stays on a burnt-out part, its drawing's own if it has one, else the view's.
                var replaced = false;
                if (drawsItself)
                {
                    try
                    {
                        replaced = data.Drawing!.DrawBurntMark(painter);
                    }
                    catch (Exception exception)
                    {
                        _failed.Add(id);
                        log.Write(new PartDrawingFailed(data.ModId, data.Id, id, exception));
                        threw = true;
                    }
                }

                if (!replaced)
                    BurnOutPainter.DrawMark(workbench, part.Bounds);
            }

            if (PinLabels.Has(part.Part))
                PinLabels.Draw(workbench, data, part.Origin, part.Pins, part.Orientation, zoom);
        }

        foreach (var wire in layout.Wires)
        {
            if (wire.Conductors > 1)
                PackagePainter.Cable(workbench, wire.Curve, wire.Wire.Wire.Id, wire.Conductors, wire.FromPlugs ?? [], wire.ToPlugs ?? []);
            else
                PackagePainter.Wire(workbench, wire.Curve, wire.Wire.Wire.Id);
        }

        return threw;
    }
}
