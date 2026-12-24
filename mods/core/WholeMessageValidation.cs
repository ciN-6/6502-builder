using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The Whole message validation, <c>core.whole-message</c>: the 8×2 LCD shows a message, each of its lines at the start of
/// its own row, and the other cells empty. Its one parameter is <c>message</c>, whose <c>\n</c> (a line feed) separates the
/// two lines, so another tech or mod asks for another message without C#. Its judge reads the LCD's reading, never its
/// pins. A <c>█</c> in the message asks for the full block, the byte <c>$FF</c>. A trial is the message's characters, spaces excluded: one work unit for each one that shows in its place.
/// </summary>
/// <remarks>
/// The validation as the mod's class lists it has no message yet; <see cref="Configure"/> gives the one a tech uses, and
/// refuses a message of more than two lines, of a line longer than the 8 cells of a row, that the screen cannot show, or
/// that has no character to see.
/// </remarks>
public sealed class WholeMessageValidation : IValidation
{
    /// <summary>The id of the validation.</summary>
    public const string ValidationId = "core.whole-message";

    /// <summary>The name of its parameter.</summary>
    public const string MessageParameter = "message";

    private readonly string _expected;
    private readonly int _characters;

    /// <summary>The validation as the mod's class lists it, with no message.</summary>
    public WholeMessageValidation() : this("", 0) { }

    private WholeMessageValidation(string expected, int characters)
    {
        _expected = expected;
        _characters = characters;
    }

    /// <inheritdoc/>
    public string Id => ValidationId;

    /// <inheritdoc/>
    public string NameKey => "core.validation.whole-message";

    /// <inheritdoc/>
    public string InterfacePart => Lcd8x2.Data.Id;

    /// <inheritdoc/>
    public IReadOnlyList<string> Parameters { get; } = [MessageParameter];

    /// <inheritdoc/>
    public IValidation Configure(IReadOnlyDictionary<string, string> values)
    {
        var lines = values[MessageParameter].Split('\n');
        if (lines.Length > Lcd8x2.Rows)
            throw new ArgumentException($"the message has {lines.Length} lines: the screen has {Lcd8x2.Rows}.");
        var grid = new char[Lcd8x2.Columns * Lcd8x2.Rows];
        Array.Fill(grid, ' ');
        var characters = 0;
        for (var row = 0; row < lines.Length; row++)
        {
            var line = lines[row];
            if (line.Length > Lcd8x2.Columns)
                throw new ArgumentException($"line {row + 1} has {line.Length} characters: a row of the screen shows {Lcd8x2.Columns}.");
            foreach (var character in line)
            {
                if (!LcdJudging.Shows(character) && character != LcdJudging.FullBlock)
                    throw new ArgumentException($"the screen cannot show the character U+{(int)character:X4}.");
                if (character != ' ')
                    characters++;
            }
            // The screen holds bytes: the full block of the message is the one it shows for $FF.
            line.Replace(LcdJudging.FullBlock, LcdJudging.FullBlockCode).CopyTo(0, grid, row * Lcd8x2.Columns, line.Length);
        }
        if (characters == 0)
            throw new ArgumentException("the message has no character to see.");
        return new WholeMessageValidation(new string(grid), characters);
    }

    /// <inheritdoc/>
    public int TrialLength => _characters;

    /// <inheritdoc/>
    public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

    /// <inheritdoc/>
    public IJudge CreateJudge() => new WholeMessageJudge(_expected);
}

/// <summary>
/// The judge of the Whole message validation. It reads the LCD's reading (the character of each cell, whether the display
/// is on and the contrast), and the screen counts only when it is readable, as for the Scrolling message
/// (<see cref="LcdContrast.PaleVolts"/> to <see cref="LcdContrast.GhostVolts"/>). The cursor and the way the message was
/// written do not count.
/// </summary>
/// <remarks>
/// <para>
/// A trial opens as soon as the screen is readable and shows nothing false: each cell shows its expected character or is
/// empty. A work unit is a character, not a space, that shows in its place, in any order; the ones already there when the
/// trial opens count at once, so a contrast set after the writing completes the trial with no time at all. It breaks on a
/// wrong character (a character where none is expected included, so a message that scrolls breaks it), on a right character
/// that is erased, or on a screen no longer readable. When the screen shows nothing false again, a new trial opens. Once
/// every character shows, the trial is complete and the judge waits for the screen to change again.
/// </para>
/// <para>
/// The judge is called whenever the LCD is, and acts only when the readable state or the characters changed.
/// </para>
/// </remarks>
public sealed class WholeMessageJudge : IJudge
{
    private static readonly int CharsOffset = Lcd8x2.Reading.Offset("chars");
    private static readonly int OnOffset = Lcd8x2.Reading.Offset("on");
    private static readonly int ContrastOffset = Lcd8x2.Reading.Offset("contrast");
    private static readonly int Cells = Lcd8x2.Columns * Lcd8x2.Rows;

    private readonly string _expected;
    private readonly int _total;
    private readonly int[] _last = new int[Cells];
    private readonly bool[] _counted = new bool[Cells];
    private bool _seen, _lastReadable, _open, _complete;

    internal WholeMessageJudge(string expected)
    {
        _expected = expected;
        foreach (var character in expected)
        {
            if (character != ' ')
                _total++;
        }
    }

    /// <inheritdoc/>
    public void Begin(IJudgeContext context)
    {
        _seen = false;
        _open = false;
        _complete = false;
        Array.Clear(_counted);
        Observe(context);
    }

    /// <inheritdoc/>
    public void Observe(IJudgeContext context)
    {
        var reading = context.Reading;
        if (reading.Length < Lcd8x2.Reading.Size) return;

        var readable = LcdJudging.IsReadable(reading[OnOffset], reading[ContrastOffset]);
        var changed = !_seen || readable != _lastReadable;
        for (var cell = 0; cell < Cells; cell++)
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
                Close(context, new Gap(LcdJudging.UnreadableGap, 1, 0));
            return;
        }

        var shown = 0;
        var wrong = -1;
        var erased = -1;
        for (var cell = 0; cell < Cells; cell++)
        {
            if (_last[cell] == _expected[cell])
            {
                if (_expected[cell] != ' ')
                    shown++;
            }
            else if (_last[cell] != ' ')
            {
                if (wrong < 0)
                    wrong = cell;
            }
            else if (_open && _counted[cell] && erased < 0)
            {
                erased = cell;
            }
        }

        var offending = wrong >= 0 ? wrong : erased;
        if (_open && offending >= 0)
            Close(context, new Gap(LcdJudging.CharacterGap, _expected[offending], _last[offending]));
        if (wrong >= 0)
        {
            _complete = false;
            Array.Clear(_counted);
            return;
        }

        if (_complete)
        {
            // Nothing was erased or added: the screen still shows the whole message and the trial stays complete.
            if (shown == _total) return;
            _complete = false;
            Array.Clear(_counted);
        }

        if (!_open)
        {
            _open = true;
            Array.Clear(_counted);
            context.StartTrial();
        }
        for (var cell = 0; cell < Cells; cell++)
        {
            if (!_counted[cell] && _expected[cell] != ' ' && _last[cell] == _expected[cell])
            {
                _counted[cell] = true;
                context.WorkUnit();
            }
        }
        if (shown == _total)
        {
            _open = false;
            _complete = true;
        }
    }

    private void Close(IJudgeContext context, in Gap gap)
    {
        _open = false;
        _complete = false;
        Array.Clear(_counted);
        context.Break(gap);
    }
}
