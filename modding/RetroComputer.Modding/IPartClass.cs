namespace RetroComputer.Modding;

/// <summary>
/// The C# class of a part, named by the <c>class</c> of the part's data file in a mod: what the data file
/// cannot say. It makes the part's chip and gives the data held in code or generated, such as a
/// processor's opcode table or the holes of a breadboard. Everything else stays in the data file.
/// </summary>
/// <remarks>
/// The mod loader makes one instance, with the class's public constructor without parameters, when it
/// loads the mod. Each member adds nothing by default; data the class gives must not also be in the file.
/// </remarks>
public interface IPartClass
{
    /// <summary>A new instance of the part's chip, one per placed part; <see langword="null"/> for a part with none.</summary>
    IChip? CreateChip() => null;

    /// <summary>What the part draws over its package; <see langword="null"/> for the package alone.</summary>
    IPartDrawing? Drawing => null;

    /// <summary>For a processor, its opcode table; <see langword="null"/> for a part that runs no program.</summary>
    OpcodeTable? Opcodes => null;

    /// <summary>For a processor, the assembler of its programs; <see langword="null"/> for a part that runs no program.</summary>
    IAssembler? Assembler => null;

    /// <summary>The holes other parts plug into, when they are generated rather than listed in the file.</summary>
    IReadOnlyList<HoleData> Holes => [];

    /// <summary>The holes joined by metal, when they are generated rather than listed in the file.</summary>
    IReadOnlyList<HoleGroupData> HoleGroups => [];

    /// <summary>
    /// The holes of the part at a grade, when they are generated and replace the part's (see <see cref="GradeData.Holes"/>);
    /// <see langword="null"/>, the default, for a grade that keeps the part's.
    /// </summary>
    IReadOnlyList<HoleData>? HolesAt(string gradeId) => null;

    /// <summary>
    /// The hole groups of the part at a grade, when they are generated and replace the part's
    /// (see <see cref="GradeData.HoleGroups"/>); <see langword="null"/>, the default, for a grade that keeps the part's.
    /// </summary>
    IReadOnlyList<HoleGroupData>? HoleGroupsAt(string gradeId) => null;
}
