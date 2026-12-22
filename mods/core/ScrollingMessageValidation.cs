using System.Globalization;
using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The Scrolling message validation, <c>core.scrolling-message</c>: a message longer than the 8 cells of the 8×1 LCD
/// shows its first <see cref="Lcd8x1.Columns"/> characters, then shifts one cell to the left at a time to its last
/// window. Its one parameter is <c>message</c>, so another tech or mod asks for another message without C#. Its judge
/// reads the LCD's reading, never its pins. A trial is the message's length less the width of the screen: one work unit
/// for each correct shift.
/// </summary>
/// <remarks>
/// The validation as the mod's class lists it has no message yet; <see cref="Configure"/> gives the one a tech uses, and
/// refuses a message that is too short to scroll, that the screen cannot show, or whose windows do not all differ from the
/// next (the screen would not change, so a judge could not see the shift).
/// </remarks>
public sealed class ScrollingMessageValidation : IValidation
{
    /// <summary>The id of the validation.</summary>
    public const string ValidationId = "core.scrolling-message";

    /// <summary>The name of its parameter.</summary>
    public const string MessageParameter = "message";

    private readonly string _message;

    /// <summary>The validation as the mod's class lists it, with no message.</summary>
    public ScrollingMessageValidation() : this("") { }

    private ScrollingMessageValidation(string message) => _message = message;

    /// <inheritdoc/>
    public string Id => ValidationId;

    /// <inheritdoc/>
    public string NameKey => "core.validation.scrolling-message";

    /// <inheritdoc/>
    public string InterfacePart => Lcd8x1.Data.Id;

    /// <inheritdoc/>
    public IReadOnlyList<string> Parameters { get; } = [MessageParameter];

    /// <inheritdoc/>
    public IValidation Configure(IReadOnlyDictionary<string, string> values)
    {
        var message = values[MessageParameter];
        if (message.Length <= Lcd8x1.Columns)
            throw new ArgumentException($"the message is too short to scroll: it needs more than {Lcd8x1.Columns} characters, not {message.Length}.");
        if (message.Length > St7066U.DdramSize)
            throw new ArgumentException($"the message is too long for the screen's memory: at most {St7066U.DdramSize} characters, not {message.Length}.");
        foreach (var character in message)
        {
            if (!Shows(character))
                throw new ArgumentException($"the screen cannot show the character U+{(int)character:X4}.");
        }
        for (var window = 0; window + Lcd8x1.Columns < message.Length; window++)
        {
            if (string.CompareOrdinal(message, window, message, window + 1, Lcd8x1.Columns) == 0)
                throw new ArgumentException($"the screen would not change between the windows {window} and {window + 1}, so a shift could not be seen.");
        }
        return new ScrollingMessageValidation(message);
    }

    /// <summary>Whether the screen shows this character as itself: the ASCII block of its table but the yen sign at <c>5C</c> and the arrows after <c>7D</c>.</summary>
    public static bool Shows(char character) => character is >= (char)0x20 and <= (char)0x7D && character != '\\';

    /// <inheritdoc/>
    public int TrialLength => _message.Length - Lcd8x1.Columns;

    /// <inheritdoc/>
    public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

    /// <inheritdoc/>
    public IJudge CreateJudge() => new ScrollingMessageJudge(_message);
}

/// <summary>
/// The judge of the Scrolling message validation. It reads the LCD's reading: the character of each cell, whether the
/// display is on and the contrast, <c>VDD − V0</c>. The screen is readable when it is on and the contrast is from
/// <see cref="LcdContrast.PaleVolts"/> to <see cref="LcdContrast.GhostVolts"/>, 4.2 V to 4.6 V; what it shows otherwise
/// counts for nothing. The cursor does not count, nor does the way the shift is made.
/// </summary>
/// <remarks>
/// <para>
/// Readable and showing the first window opens a trial. A work unit is the next window, one cell to the left, after the
/// one before it stayed on the screen for <see cref="WindowNanoseconds"/>: the last window counts as soon as it shows, as
/// a judge cannot wake by itself. Any other window (a shift to the right, a skipped cell, other content), a window left
/// too soon or a screen no longer readable breaks the trial; a new one opens at the next readable first window. Once the
/// last window shows, the trial is complete and the judge waits for the first one again.
/// </para>
/// <para>
/// The judge is called whenever the LCD is, and acts only when the readable state or the characters changed.
/// </para>
/// </remarks>
public sealed class ScrollingMessageJudge : IJudge
{
    /// <summary>How long each window must stay before it is left, in simulated nanoseconds: 250 ms.</summary>
    public const long WindowNanoseconds = 250_000_000;

    /// <summary>The gaps it keeps: the screen is not readable (expected 1, received 0), the character expected and seen, the milliseconds expected and seen.</summary>
    public const string UnreadableGap = "core.scrolling-message.gap.unreadable", CharacterGap = "core.scrolling-message.gap.character",
        DurationGap = "core.scrolling-message.gap.duration";

    private static readonly int CharsOffset = Lcd8x1.Reading.Offset("chars");
    private static readonly int OnOffset = Lcd8x1.Reading.Offset("on");
    private static readonly int ContrastOffset = Lcd8x1.Reading.Offset("contrast");

    private readonly string _message;
    private readonly int[] _last = new int[Lcd8x1.Columns];
    private bool _seen, _lastReadable;
    private bool _open;
    private int _window;
    private long _since;

    internal ScrollingMessageJudge(string message) => _message = message;

    /// <inheritdoc/>
    public void Begin(IJudgeContext context)
    {
        _seen = false;
        _open = false;
        Observe(context);
    }

    /// <inheritdoc/>
    public void Observe(IJudgeContext context)
    {
        var reading = context.Reading;
        if (reading.Length < Lcd8x1.Reading.Size) return;

        var contrast = reading[ContrastOffset];
        var readable = reading[OnOffset] >= 1 && contrast >= LcdContrast.PaleVolts && contrast <= LcdContrast.GhostVolts;

        var changed = !_seen || readable != _lastReadable;
        for (var cell = 0; cell < Lcd8x1.Columns; cell++)
        {
            var code = (int)reading[CharsOffset + cell];
            if (code != _last[cell])
            {
                changed = true;
                _last[cell] = code;
            }
        }
        _seen = true;
        _lastReadable = readable;
        if (!changed) return;

        if (!readable)
        {
            if (_open)
            {
                _open = false;
                context.Break(new Gap(UnreadableGap, 1, 0));
            }
            return;
        }

        if (_open)
        {
            var next = _window + 1;
            var mismatch = FirstMismatch(next);
            if (mismatch < 0)
            {
                var shown = context.Now - _since;
                if (shown >= WindowNanoseconds)
                {
                    _window = next;
                    _since = context.Now;
                    context.WorkUnit();
                    if (_window == _message.Length - Lcd8x1.Columns)
                        _open = false;
                    return;
                }
                _open = false;
                context.Break(new Gap(DurationGap, WindowNanoseconds / 1_000_000, shown / 1_000_000));
                return;
            }
            _open = false;
            context.Break(new Gap(CharacterGap, _message[next + mismatch], _last[mismatch]));
        }

        if (FirstMismatch(0) < 0)
        {
            _open = true;
            _window = 0;
            _since = context.Now;
            context.StartTrial();
        }
    }

    /// <summary>The first cell whose character is not the one the window shows, or −1 when the screen shows the window.</summary>
    private int FirstMismatch(int window)
    {
        for (var cell = 0; cell < Lcd8x1.Columns; cell++)
        {
            if (_last[cell] != _message[window + cell])
                return cell;
        }
        return -1;
    }
}
