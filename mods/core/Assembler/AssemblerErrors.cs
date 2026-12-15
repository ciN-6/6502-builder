namespace RetroComputer.Mods.Core.Assembler;

/// <summary>
/// The keys of the errors the assembler reports, each with its English text in <c>mods/core/lang/en.json</c>.
/// Their arguments are named in the comment of each.
/// </summary>
public static class AssemblerErrors
{
    /// <summary>An instruction written in column 1, where vasm reads a label: <c>{mnemonic}</c>.</summary>
    public const string InstructionInColumnOne = "core.asm.error.instruction-in-column-one";

    /// <summary>A directive written in column 1, where vasm reads a label: <c>{directive}</c>.</summary>
    public const string DirectiveInColumnOne = "core.asm.error.directive-in-column-one";

    /// <summary>Column 1 holds something that is not a label: <c>{text}</c>.</summary>
    public const string InvalidLabel = "core.asm.error.invalid-label";

    /// <summary>A mnemonic the processor does not have: <c>{mnemonic}</c>.</summary>
    public const string UnknownMnemonic = "core.asm.error.unknown-mnemonic";

    /// <summary>A directive the assembler does not know: <c>{directive}</c>.</summary>
    public const string UnknownDirective = "core.asm.error.unknown-directive";

    /// <summary>An instruction that has no such addressing mode: <c>{mnemonic}</c>.</summary>
    public const string InvalidAddressingMode = "core.asm.error.invalid-addressing-mode";

    /// <summary>An operand, or a value in it, is missing.</summary>
    public const string OperandExpected = "core.asm.error.operand-expected";

    /// <summary>Something that has no place there: <c>{text}</c>.</summary>
    public const string Unexpected = "core.asm.error.unexpected";

    /// <summary>A parenthesis opened and never closed.</summary>
    public const string ParenthesisNotClosed = "core.asm.error.parenthesis-not-closed";

    /// <summary>A string with no closing quote.</summary>
    public const string UnterminatedString = "core.asm.error.unterminated-string";

    /// <summary>A string of more than one character where a number is expected: <c>{text}</c>.</summary>
    public const string StringAsNumber = "core.asm.error.string-as-number";

    /// <summary>A character outside ASCII, which has no byte: <c>{character}</c>.</summary>
    public const string NotAscii = "core.asm.error.not-ascii";

    /// <summary>A number written wrong: <c>{text}</c>.</summary>
    public const string InvalidNumber = "core.asm.error.invalid-number";

    /// <summary>A symbol no line defines: <c>{symbol}</c>.</summary>
    public const string UndefinedSymbol = "core.asm.error.undefined-symbol";

    /// <summary>A label defined a second time: <c>{symbol}</c>.</summary>
    public const string LabelRedefined = "core.asm.error.label-redefined";

    /// <summary>A symbol given a value a second time with <c>=</c>: <c>{symbol}</c>.</summary>
    public const string SymbolRedefined = "core.asm.error.symbol-redefined";

    /// <summary>A division by zero.</summary>
    public const string DivisionByZero = "core.asm.error.division-by-zero";

    /// <summary>A value that does not fit in a byte, −128 to 255: <c>{value}</c>.</summary>
    public const string ByteOutOfRange = "core.asm.error.byte-out-of-range";

    /// <summary>A value that does not fit in a word, −32768 to 65535: <c>{value}</c>.</summary>
    public const string WordOutOfRange = "core.asm.error.word-out-of-range";

    /// <summary>An address outside page zero for a mode that only reaches page zero: <c>{value}</c>.</summary>
    public const string NotZeroPage = "core.asm.error.not-zero-page";

    /// <summary>An address outside $0000–$FFFF: <c>{value}</c>.</summary>
    public const string AddressOutOfRange = "core.asm.error.address-out-of-range";

    /// <summary>A branch farther than −128 or +127 bytes: <c>{distance}</c>.</summary>
    public const string BranchOutOfRange = "core.asm.error.branch-out-of-range";

    /// <summary>Bytes written past $FFFF.</summary>
    public const string PastEndOfMemory = "core.asm.error.past-end-of-memory";

    /// <summary>Bytes written where an earlier <c>.org</c> already wrote: <c>{address}</c>.</summary>
    public const string Overlap = "core.asm.error.overlap";

    /// <summary>Every key, for the tests that check each has a text.</summary>
    public static IReadOnlyList<string> All =>
    [
        InstructionInColumnOne, DirectiveInColumnOne, InvalidLabel, UnknownMnemonic, UnknownDirective,
        InvalidAddressingMode, OperandExpected, Unexpected, ParenthesisNotClosed, UnterminatedString,
        StringAsNumber, NotAscii, InvalidNumber, UndefinedSymbol, LabelRedefined, SymbolRedefined,
        DivisionByZero, ByteOutOfRange, WordOutOfRange, NotZeroPage, AddressOutOfRange, BranchOutOfRange,
        PastEndOfMemory, Overlap,
    ];
}
