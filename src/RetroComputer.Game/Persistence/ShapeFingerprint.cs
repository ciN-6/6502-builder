using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using RetroComputer.Modding;

namespace RetroComputer.Game.Persistence;

/// <summary>
/// A short digest of what placing a part depends on: its package, its number of conductors if it is a cable, its pin count, its holes with their
/// places, the size of its non-volatile memory, whose saved bytes must fit it, and its socket, whose saved chip must fit it. Saved beside each placed part, it tells on load whether a mod has changed the part's shape since,
/// which makes it a ghost part (ADR-0006). Its price, name or behaviour may change freely.
/// </summary>
public static class ShapeFingerprint
{
    /// <summary>
    /// The fingerprint of a part's shape at the grade it is placed at (its holes are the grade's, if it replaces them):
    /// sixteen lowercase hexadecimal digits. A part placed at a grade that keeps its holes has the fingerprint it always had.
    /// </summary>
    public static string Of(PartData part, string? grade = null)
    {
        ArgumentNullException.ThrowIfNull(part);

        var shape = new StringBuilder();
        shape.Append(part.Package switch
        {
            DipPackage dip => string.Create(CultureInfo.InvariantCulture, $"dip {dip.PinCount} {dip.Width}")
                + (dip.Legs is { } legs ? $" legs {string.Join(' ', legs)}" : ""),
            PinPatternPackage pattern => string.Create(CultureInfo.InvariantCulture, $"PinPatternPackage {pattern.PinCount} {string.Join(' ', pattern.Offsets.Select(offset => $"{offset.X},{offset.Y}"))} {pattern.Body}"),
            _ => string.Create(CultureInfo.InvariantCulture, $"{part.Package.GetType().Name} {part.Package.PinCount}"),
        });
        // Only a cable says its conductors, so that a wire keeps the fingerprint it was saved with.
        if (part.Package is WirePackage { Conductors: > 1 } cable)
            shape.Append(CultureInfo.InvariantCulture, $"|conductors {cable.Conductors}");
        shape.Append(CultureInfo.InvariantCulture, $"|pins {part.Pins.Count}");
        foreach (var hole in part.HolesAt(grade))
            shape.Append(CultureInfo.InvariantCulture, $"|{hole.Name} {hole.XMils} {hole.YMils}");
        // Only a part with content says so, so that the others keep the fingerprint they were saved with.
        if (part.Content is { } content)
            shape.Append(CultureInfo.InvariantCulture, $"|content {content.Size}");
        // Likewise only a part with a socket, whose saved chip must fit it.
        if (part.Socket is { } socket)
            shape.Append(CultureInfo.InvariantCulture, $"|socket {socket.PinCount} {socket.Width} {socket.XMils} {socket.YMils}");

        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(shape.ToString()));
        return Convert.ToHexStringLower(digest.AsSpan(0, 8));
    }
}
