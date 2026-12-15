using RetroComputer.Modding;

namespace RetroComputer.Mods.Core.Assembler;

/// <summary>
/// The assembler of the 6502 family, driven by a processor's <see cref="OpcodeTable"/>: a mod of the family
/// supplies only its table. It reads the subset of vasm's oldstyle syntax the videos use, as
/// <c>vasm6502_oldstyle -Fbin -dotdir -c02</c> does, and writes the same bytes.
/// </summary>
/// <remarks>
/// <para>
/// A line is a label in column 1 (a colon after it is optional), then an indented instruction or directive,
/// then a comment from <c>;</c>; or <c>NAME = expression</c> in column 1. An instruction in column 1 is an
/// error, where vasm would read it as a label. Directives: <c>.org</c>, <c>.word</c>, <c>.byte</c>,
/// <c>.asciiz</c>. Numbers are <c>$</c> hexadecimal, <c>%</c> binary or decimal; a character between quotes
/// is its code. Symbols are case-sensitive, mnemonics and directives are not.
/// </para>
/// <para>
/// An address that fits in a byte takes page zero when the instruction has it, even when its symbol is
/// defined further down: the source is laid out again until nothing moves, as vasm does. The image runs
/// from the lowest address written to the highest, gaps filled with zeros.
/// </para>
/// <para>Stricter than vasm where vasm only warns: a value that does not fit is an error, never cut.</para>
/// </remarks>
public sealed class OldstyleAssembler : IAssembler
{
    // Passes after which an instruction may still take page zero; after them, it only grows, so the
    // layout settles.
    private const int ShrinkingPasses = 8;
    private const int MaxPasses = 64;

    private readonly InstructionSet _instructions;

    /// <param name="opcodes">The opcode table of the processor whose programs it assembles.</param>
    public OldstyleAssembler(OpcodeTable opcodes)
    {
        ArgumentNullException.ThrowIfNull(opcodes);
        _instructions = new InstructionSet(opcodes);
        Disassembler = new OldstyleDisassembler(opcodes);
    }

    /// <inheritdoc/>
    public IDisassembler? Disassembler { get; }

    /// <inheritdoc/>
    public AssemblerResult Assemble(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var parser = new OldstyleParser(_instructions);
        parser.Parse(source);
        var lines = parser.Lines;

        var forcedLong = new bool[lines.Count];
        Pass? pass = null;
        for (var number = 0; number < MaxPasses; number++)
        {
            var next = new Pass(_instructions, lines, pass, forcedLong, number >= ShrinkingPasses);
            next.Run();
            var settled = pass is not null && next.SameLayout(pass);
            pass = next;
            if (settled)
                break;
        }

        var errors = new List<AssemblerError>(parser.Errors);
        errors.AddRange(pass!.Errors);
        var (origin, bytes) = pass.Image(errors);
        errors.Sort(static (a, b) => a.Line != b.Line ? a.Line.CompareTo(b.Line) : a.Column.CompareTo(b.Column));

        return new AssemblerResult(
            errors.Count == 0 ? origin : 0,
            errors.Count == 0 ? bytes : [],
            errors.Count == 0 ? pass.AddressLines : [],
            errors,
            Segments(parser.Segments, errors));
    }

    /// <summary>The parser's segments, where each error turns the segment it starts on into an error.</summary>
    private static List<SourceSegment> Segments(IReadOnlyList<SourceSegment> parsed, List<AssemblerError> errors)
    {
        var segments = new List<SourceSegment>(parsed);
        foreach (var error in errors)
        {
            var found = false;
            for (var i = 0; i < segments.Count; i++)
            {
                if (segments[i].Line == error.Line && segments[i].Column == error.Column && segments[i].Kind != SegmentKind.Comment)
                {
                    segments[i] = segments[i] with { Kind = SegmentKind.Error };
                    found = true;
                }
            }
            if (!found)
                segments.Add(new SourceSegment(error.Line, error.Column, 1, SegmentKind.Error));
        }
        segments.Sort(static (a, b) => a.Line != b.Line ? a.Line.CompareTo(b.Line) : a.Column.CompareTo(b.Column));
        return segments;
    }

    /// <summary>One layout of the source: the symbols' values, each line's size and bytes, and the errors met.</summary>
    private sealed class Pass
    {
        private const int MemorySize = 0x10000;

        private readonly InstructionSet _instructions;
        private readonly IReadOnlyList<SourceLine> _lines;
        private readonly Pass? _previous;
        private readonly bool[] _forcedLong;
        private readonly bool _growOnly;
        private readonly Dictionary<string, long> _symbols = new(StringComparer.Ordinal);
        private readonly int[] _sizes;
        private readonly byte[] _memory = new byte[MemorySize];
        private readonly List<Section> _sections = [new Section(0, 0, 0, counts: false)];
        private long _pc;
        private bool _pastEnd;
        private int _line;

        public Pass(InstructionSet instructions, IReadOnlyList<SourceLine> lines, Pass? previous, bool[] forcedLong, bool growOnly)
        {
            _instructions = instructions;
            _lines = lines;
            _previous = previous;
            _forcedLong = forcedLong;
            _growOnly = growOnly;
            _sizes = new int[lines.Count];
        }

        public List<AssemblerError> Errors { get; } = [];

        public List<AddressLine> AddressLines { get; } = [];

        public void Run()
        {
            for (var index = 0; index < _lines.Count; index++)
            {
                var line = _lines[index];
                _line = line.Number;
                _pastEnd = false;
                var start = _pc;

                if (line.Label is not null)
                {
                    Current.Counts = true;
                    if (_symbols.ContainsKey(line.Label))
                        Error(AssemblerErrors.LabelRedefined, line.LabelColumn, TextArgument.Raw("symbol", line.Label));
                    else
                        _symbols.Add(line.Label, _pc);
                }

                switch (line.Statement)
                {
                    case SymbolStatement symbol:
                        Define(symbol);
                        break;
                    case DirectiveStatement directive:
                        Directive(directive);
                        break;
                    case InstructionStatement instruction:
                        Instruction(index, instruction);
                        break;
                }

                if (line.Statement is not DirectiveStatement { Kind: DirectiveKind.Org })
                {
                    _sizes[index] = (int)(_pc - start);
                    var written = Math.Min(_pc, MemorySize) - start;
                    if (written > 0)
                        AddressLines.Add(new AddressLine((int)start, (int)written, _line));
                }
            }
            Current.End = _pc;
        }

        /// <summary>Whether this pass laid the source out as <paramref name="other"/> did: same sizes, same symbols.</summary>
        public bool SameLayout(Pass other)
        {
            if (_symbols.Count != other._symbols.Count)
                return false;
            foreach (var (name, value) in _symbols)
            {
                if (!other._symbols.TryGetValue(name, out var was) || was != value)
                    return false;
            }
            return ((ReadOnlySpan<int>)_sizes).SequenceEqual(other._sizes);
        }

        /// <summary>
        /// The image, from the lowest address of a section to the highest; an overlap of two sections is added
        /// to <paramref name="errors"/>.
        /// </summary>
        public (int Origin, byte[] Bytes) Image(List<AssemblerError> errors)
        {
            var counted = new List<(Section Section, int Order)>();
            for (var i = 0; i < _sections.Count; i++)
            {
                if (_sections[i].Counts)
                    counted.Add((_sections[i], i));
            }
            if (counted.Count == 0)
                return (0, []);

            counted.Sort(static (a, b) => a.Section.Start != b.Section.Start ? a.Section.Start.CompareTo(b.Section.Start) : a.Order.CompareTo(b.Order));
            var end = counted[0].Section.End;
            for (var i = 1; i < counted.Count; i++)
            {
                var section = counted[i].Section;
                if (section.Start < end)
                {
                    errors.Add(new AssemblerError(AssemblerErrors.Overlap, section.Line, section.Column,
                        [TextArgument.Raw("address", $"${section.Start:X4}")]));
                }
                end = Math.Max(end, section.End);
            }

            var origin = (int)counted[0].Section.Start;
            var last = (int)Math.Min(end, MemorySize);
            return (origin, _memory[origin..Math.Max(origin, last)]);
        }

        private Section Current => _sections[^1];

        private void Define(SymbolStatement symbol)
        {
            if (Evaluate(symbol.Value) is not { } value)
                return;
            if (_symbols.ContainsKey(symbol.Name))
                Error(AssemblerErrors.SymbolRedefined, symbol.Column, TextArgument.Raw("symbol", symbol.Name));
            else
                _symbols.Add(symbol.Name, value);
        }

        private void Directive(DirectiveStatement directive)
        {
            switch (directive.Kind)
            {
                case DirectiveKind.Org:
                {
                    var item = directive.Items[0];
                    if (Evaluate(item.Value!) is not { } address)
                        return;
                    if (address is < 0 or >= MemorySize)
                    {
                        Error(AssemblerErrors.AddressOutOfRange, item.Column, TextArgument.Number("value", address));
                        return;
                    }
                    Current.End = _pc;
                    _sections.Add(new Section(address, _line, directive.Column, counts: true));
                    _pc = address;
                    break;
                }

                case DirectiveKind.Word:
                    foreach (var item in directive.Items)
                    {
                        var value = Evaluate(item.Value!) ?? 0;
                        if (value is < -0x8000 or > 0xFFFF)
                            Error(AssemblerErrors.WordOutOfRange, item.Column, TextArgument.Number("value", value));
                        Emit(value);
                        Emit(value >> 8);
                    }
                    break;

                default:
                    foreach (var item in directive.Items)
                    {
                        if (item.Text is not null)
                        {
                            foreach (var character in item.Text)
                                Emit(character);
                            continue;
                        }

                        var value = Evaluate(item.Value!) ?? 0;
                        if (value is < -0x80 or > 0xFF)
                            Error(AssemblerErrors.ByteOutOfRange, item.Column, TextArgument.Number("value", value));
                        Emit(value);
                    }
                    if (directive.Kind == DirectiveKind.Asciiz)
                        Emit(0);
                    break;
            }
        }

        private void Instruction(int index, InstructionStatement instruction)
        {
            var mode = Mode(index, instruction, out var operand);
            var start = _pc;
            Emit(_instructions.Opcode(instruction.Mnemonic, mode));

            switch (mode)
            {
                case AddressingMode.Implied or AddressingMode.Accumulator or AddressingMode.Stack:
                    break;

                case AddressingMode.Immediate:
                    if (operand is { } immediate && immediate is < -0x80 or > 0xFF)
                        Error(AssemblerErrors.ByteOutOfRange, instruction.Operand!.Column, TextArgument.Number("value", immediate));
                    Emit(operand ?? 0);
                    break;

                case AddressingMode.Relative:
                    Emit(Branch(instruction.Operand!, operand, start + 2));
                    break;

                case AddressingMode.ZeroPageRelative:
                    Emit(ZeroPage(instruction.Operand!, operand));
                    Emit(Branch(instruction.Target!, Evaluate(instruction.Target!), start + 3));
                    break;

                default:
                    if (InstructionSet.OperandBytes(mode) == 1)
                    {
                        Emit(ZeroPage(instruction.Operand!, operand));
                    }
                    else
                    {
                        if (operand is { } address && address is < 0 or >= MemorySize)
                            Error(AssemblerErrors.AddressOutOfRange, instruction.Operand!.Column, TextArgument.Number("value", address));
                        Emit(operand ?? 0);
                        Emit((operand ?? 0) >> 8);
                    }
                    break;
            }
        }

        /// <summary>The mode the instruction takes, page zero whenever it can; evaluates its operand.</summary>
        private AddressingMode Mode(int index, InstructionStatement instruction, out long? operand)
        {
            operand = instruction.Operand is null ? null : Evaluate(instruction.Operand);
            if (instruction.Short is not { } shortMode)
                return instruction.Long!.Value;
            if (instruction.Long is not { } longMode)
                return shortMode;

            if (_growOnly && !_forcedLong[index] && _previous is not null
                && _previous._sizes[index] == 1 + InstructionSet.OperandBytes(longMode))
                _forcedLong[index] = true;

            return operand is >= 0 and <= 0xFF && !_forcedLong[index] ? shortMode : longMode;
        }

        private long ZeroPage(Expression expression, long? value)
        {
            if (value is { } address && address is < 0 or > 0xFF)
                Error(AssemblerErrors.NotZeroPage, expression.Column, TextArgument.Number("value", address));
            return value ?? 0;
        }

        private long Branch(Expression expression, long? target, long next)
        {
            if (target is not { } address)
                return 0;
            if (address is < 0 or >= MemorySize)
            {
                Error(AssemblerErrors.AddressOutOfRange, expression.Column, TextArgument.Number("value", address));
                return 0;
            }

            var distance = address - next;
            if (distance is < -0x80 or > 0x7F)
                Error(AssemblerErrors.BranchOutOfRange, expression.Column, TextArgument.Number("distance", distance));
            return distance;
        }

        private long? Evaluate(Expression expression)
        {
            var (value, failure, culprit) = Evaluator.Evaluate(expression, Lookup);
            switch (failure)
            {
                case EvaluationFailure.UndefinedSymbol:
                    var symbol = (SymbolExpression)culprit!;
                    Error(AssemblerErrors.UndefinedSymbol, symbol.Column, TextArgument.Raw("symbol", symbol.Name));
                    return null;
                case EvaluationFailure.DivisionByZero:
                    Error(AssemblerErrors.DivisionByZero, culprit!.Column);
                    return null;
                default:
                    return value;
            }
        }

        /// <summary>A symbol's value: as this pass defined it, or else as the previous pass did, for one defined further down.</summary>
        private long? Lookup(string name)
        {
            if (_symbols.TryGetValue(name, out var value))
                return value;
            if (_previous is not null && _previous._symbols.TryGetValue(name, out var was))
                return was;
            return null;
        }

        private void Emit(long value)
        {
            Current.Counts = true;
            if (_pc >= MemorySize)
            {
                if (!_pastEnd)
                    Error(AssemblerErrors.PastEndOfMemory, 1);
                _pastEnd = true;
            }
            else
            {
                _memory[_pc] = (byte)value;
            }
            _pc++;
        }

        private void Error(string key, int column, params TextArgument[] arguments) =>
            Errors.Add(new AssemblerError(key, _line, column, arguments));
    }

    /// <summary>
    /// Bytes from one <c>.org</c> on, or from the start of the source. The one before any <c>.org</c>
    /// only counts in the image once it holds a label or a byte, as vasm has it.
    /// </summary>
    private sealed class Section(long start, int line, int column, bool counts)
    {
        public long Start { get; } = start;

        public long End { get; set; } = start;

        public int Line { get; } = line;

        public int Column { get; } = column;

        public bool Counts { get; set; } = counts;
    }
}
