using System.Collections.Immutable;

namespace RetroComputer.Game;

/// <summary>
/// The image of the Editor: the 32 KiB the player writes in hex before the programmer writes them into a chip, kept with
/// the career and saved with it. A new career's is erased, every byte <see cref="Erased"/>, as a new chip is. Once handed
/// to the logic thread, only that thread touches it.
/// </summary>
public sealed class EditorImage
{
    /// <summary>How many bytes it holds: a 28C256's 32 KiB, chip addresses <c>$0000</c>–<c>$7FFF</c>.</summary>
    public const int Size = 32 * 1024;

    /// <summary>Where the image sits for the processor: chip address <c>$0000</c> is CPU address <c>$8000</c>.</summary>
    public const int CpuBase = 0x8000;

    /// <summary>What every byte of a new image holds, as in an erased EEPROM.</summary>
    public const byte Erased = 0xFF;

    private readonly byte[] _bytes = new byte[Size];
    private ImmutableArray<byte> _published;

    public EditorImage()
    {
        Array.Fill(_bytes, Erased);
    }

    /// <summary>Its bytes, from chip address <c>$0000</c>.</summary>
    public ReadOnlySpan<byte> Bytes => _bytes;

    /// <summary>Whether every byte is still <see cref="Erased"/>.</summary>
    public bool IsErased => _bytes.AsSpan().IndexOfAnyExcept(Erased) < 0;

    /// <summary>
    /// Its bytes as they stand, immutable, for the career summary: the same array until a write changes them, so that
    /// a summary rebuilt for another reason copies nothing.
    /// </summary>
    public ImmutableArray<byte> Published
    {
        get
        {
            if (_published.IsDefault)
                _published = [.. _bytes];
            return _published;
        }
    }

    /// <summary>Whether <paramref name="count"/> bytes from <paramref name="offset"/> lie inside the image.</summary>
    public static bool Holds(int offset, int count) => offset >= 0 && count >= 0 && offset <= Size - count;

    /// <summary>Writes <paramref name="bytes"/> from <paramref name="offset"/>.</summary>
    /// <returns>Whether a byte changed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">They do not all lie inside the image (<see cref="Holds"/>).</exception>
    public bool Write(int offset, ReadOnlySpan<byte> bytes)
    {
        if (!Holds(offset, bytes.Length))
            throw new ArgumentOutOfRangeException(nameof(offset), offset, $"{bytes.Length} bytes from {offset} do not fit in {Size}.");
        var target = _bytes.AsSpan(offset, bytes.Length);
        if (target.SequenceEqual(bytes))
            return false;
        bytes.CopyTo(target);
        _published = default;
        return true;
    }

    /// <summary>Fills the whole image with <paramref name="value"/>.</summary>
    /// <returns>Whether a byte changed.</returns>
    public bool Fill(byte value)
    {
        if (_bytes.AsSpan().IndexOfAnyExcept(value) < 0)
            return false;
        Array.Fill(_bytes, value);
        _published = default;
        return true;
    }
}
