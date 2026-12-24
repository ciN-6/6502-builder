using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The controller of the character LCDs, a Sitronix ST7066U (compatible with the HD44780): the registers, the 80
/// characters of display memory (DDRAM), the 8 user characters (CGRAM), the busy flag and the address counter, behind a
/// 14-pin interface. It is shared by the 8×1 LCD (<see cref="Lcd8x1"/>) and the 8×2 LCD (<see cref="Lcd8x2"/>); only the visible cells
/// differ: the number of columns and rows of the window it shows.
/// </summary>
/// <remarks>
/// <para>
/// The interface follows the data sheet: with E high a read gives the busy flag and the address counter (RS = 0) or a
/// byte of memory (RS = 1); a write is taken on the falling edge of E, an instruction (RS = 0) or a byte of memory
/// (RS = 1). In 4-bit mode (DL = 0) a byte takes two pulses of E on DB7–DB4, the high nibble first, and the first pulse
/// after a function set is a high nibble. A pulse that comes while the controller is busy is ignored whole, without any
/// message: a write that comes too early is lost. An <see cref="NetValue.X"/> on E is not an edge.
/// </para>
/// <para>
/// A line the chip samples reads what the net holds; <see cref="NetValue.X"/> or no level gives a bit drawn from the
/// seed. The chip pulls RS, R/W and DB0–DB7 weakly to 1 itself, so that a pin left unwired reads 1, and E weakly to 0,
/// so that a pin left unwired is never an edge. This last one departs from the real module, whose inputs float: it is
/// meant, so that a forgotten wire to E gives a display that does nothing instead of one that writes noise.
/// </para>
/// <para>
/// Times, in simulated time and counted from the falling edge of E that accepted the instruction (or the power-up):
/// 37 µs for an instruction, a write or a read of memory, 1.52 ms for <em>clear</em> and <em>home</em>, 40 ms after
/// power-up. A read of the busy flag never waits. A read of memory while busy gives <c>$FF</c> and changes nothing.
/// </para>
/// <para>
/// In two-line mode (N = 1) the address counter goes from one line to the other: <c>$27</c> to <c>$40</c> and <c>$67</c>
/// to <c>$00</c>, and the reverse when it moves down.
/// </para>
/// <para>
/// Simplifications: the 5×11 font is accepted and drawn as 5×8; an address with no memory behind it reads <c>$FF</c> and
/// takes no write; CGRAM holds 5 bits per row.
/// </para>
/// <para>
/// Its reading (<see cref="Layout"/>): <c>chars</c>, the character code in each visible cell, row after row; <c>on</c>,
/// 1 while the display is on (D); <c>dots</c>, 8 rows of 5 dots for each visible cell, whatever its character, from the
/// ROM or from the CGRAM; <c>cursor</c>, the cell the cursor lies in, or −1 when it is out of the window, then 1 if the
/// underline is on (C) and 1 if the blink is on (B), whether the display is on or not; <c>lines</c>, how many lines the
/// display scans, 1 or 2 (N + 1); <c>contrast</c>, <c>VDD − V0</c> in volts (never under 0), which the controller keeps up to date as the voltages move: it is what the screen's contrast is.
/// </para>
/// </remarks>
public sealed class St7066U
{
    /// <summary>The pins of the interface, in the order of the data sheet.</summary>
    public const int Vss = 1, Vdd = 2, V0 = 3, Rs = 4, ReadWrite = 5, Enable = 6, Db0 = 7;

    /// <summary>The voltages E crosses, at VDD = 5 V: the data sheet's V<sub>IL</sub> and V<sub>IH</sub>.</summary>
    public static EdgeThresholds EnableThresholds { get; } = new(0.6, 2.2);

    /// <summary>How many characters of display memory the controller has.</summary>
    public const int DdramSize = 80;

    /// <summary>How many bytes of CGRAM it has: 8 characters of 8 rows.</summary>
    public const int CgramSize = 64;

    /// <summary>How many characters one line holds in two-line mode.</summary>
    public const int LineSize = 40;

    /// <summary>The DDRAM address the second line starts at in two-line mode.</summary>
    private const int SecondLine = 0x40;

    /// <summary>How many rows of dots a cell has.</summary>
    public const int CellRows = CharacterRom.CellRows;

    /// <summary>The time the controller is busy after an instruction, a write or a read of memory.</summary>
    public const long InstructionNanoseconds = 37_000;

    /// <summary>The time it is busy after <em>clear</em> and <em>home</em>.</summary>
    public const long ClearNanoseconds = 1_520_000;

    /// <summary>The time it is busy after power-up.</summary>
    public const long PowerUpNanoseconds = 40_000_000;

    /// <summary>The character code of a blank cell.</summary>
    public const byte Space = 0x20;

    private readonly byte[] _ddram = new byte[DdramSize];
    private readonly byte[] _cgram = new byte[CgramSize];

    private int _ac;
    private bool _inCgram;
    private bool _increment, _shiftOnWrite;
    private bool _displayOn, _cursorOn, _blinkOn;
    private bool _eightBit, _twoLines, _tallFont;
    private int _shift;
    private long _busyUntil;
    private bool _eHigh, _fresh;

    // 4-bit mode: whether the next pulse is a high nibble, and the high nibble a write has taken.
    private bool _lowNibbleNext;
    private int _highNibble;

    // A read in progress, from the rising to the falling edge of E: the byte, whether it counts, and the drive on DB.
    private bool _reading, _readCounts, _readData;
    private int _readByte;
    private byte _driveBits, _driveMask;

    /// <param name="columns">How many characters one row of the window shows.</param>
    /// <param name="rows">How many rows the window shows, 1 or 2.</param>
    /// <exception cref="ArgumentOutOfRangeException">The window is not 1 or 2 rows, or has no column or more than a line.</exception>
    public St7066U(int columns, int rows)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(columns, LineSize);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rows, 2);
        Columns = columns;
        Rows = rows;
        Cells = columns * rows;
        CharsOffset = 0;
        OnOffset = Cells;
        DotsOffset = OnOffset + 1;
        CursorOffset = DotsOffset + Cells * CellRows;
        LinesOffset = CursorOffset + 3;
        ContrastOffset = LinesOffset + 1;
        Layout = new ReadingLayout(
        [
            new("chars", ReadingFieldKind.Bytes, Cells),
            new("on", ReadingFieldKind.Number, 1),
            new("dots", ReadingFieldKind.Bytes, Cells * CellRows),
            new("cursor", ReadingFieldKind.Number, 3),
            new("lines", ReadingFieldKind.Number, 1),
            new("contrast", ReadingFieldKind.Number, 1),
        ]);
    }

    /// <summary>How many characters one row of the window shows.</summary>
    public int Columns { get; }

    /// <summary>How many rows the window shows.</summary>
    public int Rows { get; }

    /// <summary>How many cells the window has.</summary>
    public int Cells { get; }

    /// <summary>The layout of its reading.</summary>
    public ReadingLayout Layout { get; }

    /// <summary>Where each field of the reading starts.</summary>
    public int CharsOffset { get; }

    /// <inheritdoc cref="CharsOffset"/>
    public int OnOffset { get; }

    /// <inheritdoc cref="CharsOffset"/>
    public int DotsOffset { get; }

    /// <inheritdoc cref="CharsOffset"/>
    public int CursorOffset { get; }

    /// <inheritdoc cref="CharsOffset"/>
    public int LinesOffset { get; }

    /// <inheritdoc cref="CharsOffset"/>
    public int ContrastOffset { get; }

    /// <summary>The five dots of a row of a character of the ROM, for a code from 16 to 255 (a blank cell when the table has none).</summary>
    public static int RomRow(int code, int row) => CharacterRom.Dots[code * CellRows + row];

    /// <summary>Powers the controller on: cleared, 8 bits, one line, display, cursor and blink off, I/D = 1, S = 0, busy for 40 ms; the CGRAM from the seed.</summary>
    public void PowerOn(IChipContext context)
    {
        Array.Fill(_ddram, Space);
        for (var i = 0; i < CgramSize; i++)
            _cgram[i] = (byte)context.Random.NextInt32(32);
        _ac = 0;
        _inCgram = false;
        _increment = true;
        _shiftOnWrite = false;
        _displayOn = _cursorOn = _blinkOn = false;
        _eightBit = true;
        _twoLines = false;
        _tallFont = false;
        _shift = 0;
        _busyUntil = context.Now + PowerUpNanoseconds;
        _eHigh = false;
        _fresh = true;
        _lowNibbleNext = false;
        _reading = false;
        _driveMask = 0;
        UpdateReading(context);
    }

    /// <summary>Follows the pins: a rising edge of E starts a read, a falling edge takes a write or ends a read; then drives DB and E.</summary>
    public void InputsChanged(IChipContext context)
    {
        // Right after power-up the pins have not settled on what this chip drives: E may read noise and must not be an edge.
        if (_fresh)
            _fresh = false;
        else
            FollowEnable(context);

        DrivePins(context);
    }

    /// <summary>
    /// A false pulse on a pin: on E, a whole pulse of it, up and down, or down and up again while it is high, which takes a
    /// write or makes a read as the other pins say.
    /// </summary>
    public void FalsePulse(IChipContext context, int pin)
    {
        if (pin != Enable) return;
        if (_eHigh)
        {
            EndPulse(context);
            StartRead(context);
        }
        else
        {
            StartRead(context);
            EndPulse(context);
        }
        DrivePins(context);
    }

    private void DrivePins(IChipContext context)
    {
        // The weak levels are the chip's own pulls; a strong drive on DB is a read in progress.
        UpdateContrast(context);
        context.Drive(Enable, NetValue.Weak0);
        context.Drive(Rs, NetValue.Weak1);
        context.Drive(ReadWrite, NetValue.Weak1);
        for (var bit = 0; bit < 8; bit++)
        {
            var driven = (_driveMask & (1 << bit)) != 0;
            context.Drive(
                Db0 + bit,
                driven ? ((_driveBits >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0) : NetValue.Weak1);
        }
    }

    private void FollowEnable(IChipContext context)
    {
        var level = context.Read(Enable);
        if (level.IsHigh() && !_eHigh)
        {
            _eHigh = true;
            StartRead(context);
        }
        else if (level.IsLow() && _eHigh)
        {
            _eHigh = false;
            EndPulse(context);
        }
    }

    private bool Busy(IChipContext context) => context.Now < _busyUntil;

    private void StartRead(IChipContext context)
    {
        _reading = false;
        if (!Bit(context, ReadWrite)) return;

        _reading = true;
        if (_eightBit || !_lowNibbleNext)
        {
            var data = Bit(context, Rs);
            _readData = data;
            _readCounts = !data || !Busy(context);
            _readByte = !data ? (Busy(context) ? 0x80 : 0) | _ac : (_readCounts ? DataAtCounter() : 0xFF);
        }

        if (_eightBit)
        {
            _driveBits = (byte)_readByte;
            _driveMask = 0xFF;
        }
        else if (!_lowNibbleNext)
        {
            _driveBits = (byte)(_readByte & 0xF0);
            _driveMask = 0xF0;
        }
        else
        {
            _driveBits = (byte)(_readByte << 4);
            _driveMask = 0xF0;
        }
    }

    private void EndPulse(IChipContext context)
    {
        if (_reading)
        {
            _reading = false;
            _driveMask = 0;
            EndRead(context);
            return;
        }

        if (Bit(context, ReadWrite)) return;

        // A pulse while busy is lost whole: the byte and the nibble phase of a 4-bit write.
        if (Busy(context)) return;

        var data = Bit(context, Rs);
        int value;
        if (_eightBit)
        {
            value = Byte(context, 0);
        }
        else
        {
            var nibble = Byte(context, 4) >> 4;
            if (!_lowNibbleNext)
            {
                _highNibble = nibble;
                _lowNibbleNext = true;
                return;
            }
            _lowNibbleNext = false;
            value = _highNibble << 4 | nibble;
        }

        if (data)
            WriteData(context, value);
        else
            Instruction(context, value);
        UpdateReading(context);
    }

    /// <summary>The end of a read: in 8-bit mode each one, in 4-bit mode the second nibble, closes the byte and moves the counter after a read of memory.</summary>
    private void EndRead(IChipContext context)
    {
        if (!_eightBit && !_lowNibbleNext)
        {
            _lowNibbleNext = true;
            return;
        }

        _lowNibbleNext = false;
        // What was read was memory, not the busy flag, and it was not refused: the counter moves on.
        if (_readCounts && _readData)
        {
            _ac = Step(_ac, _increment ? 1 : -1);
            _busyUntil = context.Now + InstructionNanoseconds;
            UpdateReading(context);
        }
    }

    private int DataAtCounter()
    {
        if (_inCgram) return _cgram[_ac];
        var cell = Cell(_ac);
        return cell < 0 ? 0xFF : _ddram[cell];
    }

    private void Instruction(IChipContext context, int value)
    {
        var duration = InstructionNanoseconds;
        if (value >= 0x80)
        {
            _ac = value & 0x7F;
            _inCgram = false;
        }
        else if (value >= 0x40)
        {
            _ac = value & 0x3F;
            _inCgram = true;
        }
        else if (value >= 0x20)
        {
            _eightBit = (value & 0x10) != 0;
            _twoLines = (value & 0x08) != 0;
            _tallFont = (value & 0x04) != 0; // Accepted; drawn as 5x8 anyway.
            _lowNibbleNext = false;
        }
        else if (value >= 0x10)
        {
            var right = (value & 0x04) != 0;
            if ((value & 0x08) != 0)
                ShiftDisplay(right ? -1 : 1);
            else
                _ac = Step(_ac, right ? 1 : -1);
        }
        else if (value >= 0x08)
        {
            _displayOn = (value & 0x04) != 0;
            _cursorOn = (value & 0x02) != 0;
            _blinkOn = (value & 0x01) != 0;
        }
        else if (value >= 0x04)
        {
            _increment = (value & 0x02) != 0;
            _shiftOnWrite = (value & 0x01) != 0;
        }
        else if (value >= 0x02)
        {
            _ac = 0;
            _inCgram = false;
            _shift = 0;
            duration = ClearNanoseconds;
        }
        else
        {
            Array.Fill(_ddram, Space);
            _ac = 0;
            _inCgram = false;
            _increment = true;
            _shift = 0;
            duration = ClearNanoseconds;
        }

        _busyUntil = context.Now + duration;
    }

    private void WriteData(IChipContext context, int value)
    {
        if (_inCgram)
        {
            _cgram[_ac] = (byte)(value & 0x1F);
            _ac = Step(_ac, _increment ? 1 : -1);
        }
        else
        {
            var cell = Cell(_ac);
            if (cell >= 0)
                _ddram[cell] = (byte)value;
            _ac = Step(_ac, _increment ? 1 : -1);
            if (_shiftOnWrite)
                ShiftDisplay(_increment ? 1 : -1);
        }

        _busyUntil = context.Now + InstructionNanoseconds;
    }

    /// <summary>The place in display memory of a DDRAM address, or −1 when no memory lies behind it.</summary>
    private int Cell(int address)
    {
        if (!_twoLines)
            return address < DdramSize ? address : -1;
        if (address < LineSize) return address;
        if (address >= SecondLine && address < SecondLine + LineSize) return address - SecondLine + LineSize;
        return -1;
    }

    /// <summary>
    /// The address counter one step on, wrapping in CGRAM at 64 and in DDRAM at 80 characters; in two-line mode the end of
    /// one line leads to the start of the other.
    /// </summary>
    private int Step(int address, int direction)
    {
        if (_inCgram) return (address + direction) & 0x3F;
        var cell = Cell(address);
        if (cell < 0) return (address + direction) & 0x7F;
        cell = (cell + direction + DdramSize) % DdramSize;
        return _twoLines && cell >= LineSize ? cell - LineSize + SecondLine : cell;
    }

    private void ShiftDisplay(int direction)
    {
        var length = _twoLines ? LineSize : DdramSize;
        _shift = ((_shift % length) + direction + length) % length;
    }

    /// <summary>The memory cell a cell of the window shows.</summary>
    private int CellShown(int row, int column)
    {
        if (!_twoLines)
            return row == 0 ? (_shift + column) % DdramSize : -1;
        var inLine = (_shift % LineSize + column) % LineSize;
        return row == 0 ? inLine : LineSize + inLine;
    }

    private void UpdateReading(IChipContext context)
    {
        var reading = context.Reading;
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < Columns; column++)
            {
                var cell = row * Columns + column;
                var memory = CellShown(row, column);
                var code = memory < 0 ? Space : _ddram[memory];
                reading[CharsOffset + cell] = code;
                for (var dotRow = 0; dotRow < CellRows; dotRow++)
                    reading[DotsOffset + cell * CellRows + dotRow] = code < 16 ? _cgram[(code & 7) * CellRows + dotRow] & 0x1F : CharacterRom.Dots[code * CellRows + dotRow];
            }
        }

        reading[OnOffset] = _displayOn ? 1 : 0;
        reading[CursorOffset] = CursorCell();
        reading[CursorOffset + 1] = _cursorOn ? 1 : 0;
        reading[CursorOffset + 2] = _blinkOn ? 1 : 0;
        reading[LinesOffset] = _twoLines ? 2 : 1;
        UpdateContrast(context);
    }

    /// <summary>Writes the contrast, VDD − V0, into the reading.</summary>
    private void UpdateContrast(IChipContext context) =>
        context.Reading[ContrastOffset] = Math.Max(0, context.Voltage(Vdd) - context.Voltage(V0));

    /// <summary>The cell of the window the cursor lies in, or −1 when it is out of it or the counter addresses the CGRAM.</summary>
    private int CursorCell()
    {
        if (_inCgram) return -1;
        var memory = Cell(_ac);
        if (memory < 0) return -1;
        if (!_twoLines)
        {
            var offset = (memory - _shift % DdramSize + DdramSize) % DdramSize;
            return offset < Columns ? offset : -1;
        }

        var row = memory < LineSize ? 0 : 1;
        if (row >= Rows) return -1;
        var offsetInLine = (memory - row * LineSize - _shift % LineSize + LineSize) % LineSize;
        return offsetInLine < Columns ? row * Columns + offsetInLine : -1;
    }

    /// <summary>The level a pin gives: what its net holds, or a bit drawn from the seed when it holds no level.</summary>
    private static bool Bit(IChipContext context, int pin)
    {
        var value = context.Read(pin);
        if (value.IsHigh()) return true;
        if (value.IsLow()) return false;
        return context.Random.NextBoolean();
    }

    /// <summary>The byte on DB0–DB7 from a pin on, the other bits 0.</summary>
    private static int Byte(IChipContext context, int firstBit)
    {
        var value = 0;
        for (var bit = firstBit; bit < 8; bit++)
        {
            if (Bit(context, Db0 + bit))
                value |= 1 << bit;
        }
        return value;
    }
}
