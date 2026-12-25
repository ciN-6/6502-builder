using RetroComputer.Modding;
using RetroComputer.Mods.Core.Cpu;

namespace RetroComputer.Mods.Core;

// The classes the core mod's part files name: what a data file cannot say.

/// <summary>The class of <c>core.w65c02s</c>: its chip, its opcode table and its assembler.</summary>
public sealed class W65C02SPart : IPartClass
{
    public IChip? CreateChip() => new W65C02S();

    public OpcodeTable? Opcodes => W65C02S.Opcodes;

    public IAssembler? Assembler => W65C02S.Assembler;
}

/// <summary>The class of <c>core.breadboard</c>: its generated holes and strips, at each grade, and its drawing.</summary>
public sealed class BreadboardPart : IPartClass
{
    public IPartDrawing? Drawing => Breadboard.Data.Drawing;

    public IReadOnlyList<HoleData> Holes => Breadboard.Data.Holes;

    public IReadOnlyList<HoleGroupData> HoleGroups => Breadboard.Data.HoleGroups;

    public IReadOnlyList<HoleData>? HolesAt(string gradeId) => Breadboard.Data.Grade(gradeId)?.Holes;

    public IReadOnlyList<HoleGroupData>? HoleGroupsAt(string gradeId) => Breadboard.Data.Grade(gradeId)?.HoleGroups;
}

/// <summary>The class of <c>core.power-module</c>: its chip and its drawing.</summary>
public sealed class PowerModulePart : IPartClass
{
    public IChip? CreateChip() => new PowerModule();

    public IPartDrawing? Drawing => PowerModule.Data.Drawing;
}

/// <summary>The class of <c>core.clock-module</c>: its chip and its drawing.</summary>
public sealed class ClockModulePart : IPartClass
{
    public IChip? CreateChip() => new ClockModule();

    public IPartDrawing? Drawing => ClockModule.Data.Drawing;
}

/// <summary>The class of <c>core.crystal-oscillator-1mhz</c>: its chip and its metal can.</summary>
public sealed class CrystalOscillatorPart : IPartClass
{
    public IChip? CreateChip() => new CrystalOscillator();

    public IPartDrawing? Drawing => CrystalOscillator.Data.Drawing;
}

/// <summary>The class of <c>core.capacitor-100n</c>: its disc; it has no chip.</summary>
public sealed class CapacitorPart : IPartClass
{
    public IPartDrawing? Drawing => Capacitor.Data.Drawing;
}

/// <summary>The class of a resistor: its colour bands, from the value its data holds.</summary>
public abstract class ResistorClass(PartData data) : IPartClass
{
    public IPartDrawing? Drawing => data.Drawing;
}

/// <summary>The class of <c>core.resistor-1k</c>: brown, black, red bands.</summary>
public sealed class ResistorPart() : ResistorClass(Resistor.Data);

/// <summary>The class of <c>core.resistor-220</c>: red, red, brown bands.</summary>
public sealed class Resistor220Part() : ResistorClass(Resistor220.Data);

/// <summary>The class of <c>core.resistor-15</c>: brown, green, black bands.</summary>
public sealed class Resistor15Part() : ResistorClass(Resistor15.Data);

/// <summary>The class of <c>core.led</c>: its chip, which shows its brightness, and its dome.</summary>
public sealed class LedPart : IPartClass
{
    public IChip? CreateChip() => new LedChip();

    public IPartDrawing? Drawing => Led.Data.Drawing;
}

/// <summary>The class of <c>core.push-button</c>: its drawing.</summary>
public sealed class PushButtonPart : IPartClass
{
    public IPartDrawing? Drawing => PushButton.Data.Drawing;
}

/// <summary>The class of <c>core.arduino-mega</c>: its chip, running the bus monitor's sketch, and its drawing.</summary>
public sealed class ArduinoMegaPart : IPartClass
{
    public IChip? CreateChip() => new ArduinoMega();

    public IPartDrawing? Drawing => ArduinoMega.Data.Drawing;
}

/// <summary>The class of <c>core.oscilloscope</c>: its chip, which captures what its probes read, and its front.</summary>
public sealed class OscilloscopePart : IPartClass
{
    public IChip? CreateChip() => new Oscilloscope();

    public IPartDrawing? Drawing => Oscilloscope.Data.Drawing;
}

/// <summary>The class of <c>core.at28c256</c>: its chip and its silkscreen.</summary>
public sealed class At28C256Part : IPartClass
{
    public IChip? CreateChip() => new At28C256();

    public IPartDrawing? Drawing => At28C256.Data.Drawing;
}

/// <summary>The class of <c>core.as6c62256</c>: its chip and its silkscreen.</summary>
public sealed class As6c62256Part : IPartClass
{
    public IChip? CreateChip() => new As6c62256();

    public IPartDrawing? Drawing => As6c62256.Data.Drawing;
}

/// <summary>The class of <c>core.programmer</c>: its drawing. Its socket is in its data file; it has no chip.</summary>
public sealed class ProgrammerPart : IPartClass
{
    public IPartDrawing? Drawing => Programmer.Data.Drawing;
}

/// <summary>The class of <c>core.74hc00</c>: its chip and its silkscreen.</summary>
public sealed class Hc00Part : IPartClass
{
    public IChip? CreateChip() => new Hc00();

    public IPartDrawing? Drawing => Hc00.Data.Drawing;
}

/// <summary>The class of <c>core.74hc1g00</c>: its chip and its silkscreen.</summary>
public sealed class Hc1G00Part : IPartClass
{
    public IChip? CreateChip() => new Hc1G00();

    public IPartDrawing? Drawing => Hc1G00.Data.Drawing;
}

/// <summary>The class of <c>core.w65c22</c>: its chip and its silkscreen.</summary>
public sealed class W65C22Part : IPartClass
{
    public IChip? CreateChip() => new W65C22();

    public IPartDrawing? Drawing => W65C22.Data.Drawing;
}

/// <summary>The class of <c>core.lcd-8x1</c>: its chip, the ST7066U controller behind an 8×1 window, and its screen.</summary>
public sealed class Lcd8x1Part : IPartClass
{
    public IChip? CreateChip() => new Lcd8x1();

    public IPartDrawing? Drawing => Lcd8x1.Data.Drawing;
}

/// <summary>The class of <c>core.lcd-8x2</c>: its chip, the ST7066U controller behind an 8×2 window with a backlight, and its screen.</summary>
public sealed class Lcd8x2Part : IPartClass
{
    public IChip? CreateChip() => new Lcd8x2();

    public IPartDrawing? Drawing => Lcd8x2.Data.Drawing;
}

/// <summary>The class of <c>core.potentiometer-10k</c>: its drawing; it has no chip, its variable resistors are data.</summary>
public sealed class PotentiometerPart : IPartClass
{
    public IPartDrawing? Drawing => Potentiometer.Data.Drawing;
}
