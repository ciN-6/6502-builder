using RetroComputer.Modding;

namespace RetroComputer.Game;

/// <summary>
/// The Editor's source assembled into a whole image: the assembler of the processor placed gives bytes at CPU addresses,
/// which land in the image from <see cref="EditorImage.CpuBase"/>, every byte the source does not write a zero, as in
/// the file an assembler writes with its gaps filled. Runs on the logic thread, outside the simulation.
/// </summary>
public static class EditorAssembly
{
    /// <summary>
    /// The key of the error of bytes the processor would not find in the image: <c>{address}</c>, the CPU address of the
    /// first, a number written in hexadecimal.
    /// </summary>
    public const string OutsideImage = "core.editor.error.outside-image";

    /// <summary>The image <paramref name="source"/> assembles to, or the errors that keep it from assembling.</summary>
    /// <param name="assembler">The assembler of the processor placed.</param>
    /// <param name="source">The Editor's source.</param>
    /// <param name="image">The whole image, <see cref="EditorImage.Size"/> bytes from chip address <c>$0000</c>; <see langword="null"/> when there are errors.</param>
    /// <returns>The errors, in the order of the source; none when it assembled.</returns>
    public static IReadOnlyList<AssemblerError> Assemble(IAssembler assembler, string source, out byte[]? image)
    {
        ArgumentNullException.ThrowIfNull(assembler);
        ArgumentNullException.ThrowIfNull(source);
        image = null;

        var result = assembler.Assemble(source);
        if (!result.Succeeded)
            return result.Errors;

        var start = result.Origin;
        var end = result.Origin + result.Bytes.Length;
        if (result.Bytes.Length > 0 && (start < EditorImage.CpuBase || end > EditorImage.CpuBase + EditorImage.Size))
            return [Outside(result)];

        image = new byte[EditorImage.Size];
        if (result.Bytes.Length > 0)
            result.Bytes.AsSpan().CopyTo(image.AsSpan(start - EditorImage.CpuBase));
        return [];
    }

    /// <summary>The error of the first line whose bytes land outside the image, where its instruction or directive starts.</summary>
    private static AssemblerError Outside(AssemblerResult result)
    {
        foreach (var line in result.AddressLines)
        {
            if (line.Address >= EditorImage.CpuBase && line.Address + line.Length <= EditorImage.CpuBase + EditorImage.Size)
                continue;
            var address = line.Address < EditorImage.CpuBase ? line.Address : Math.Max(line.Address, EditorImage.CpuBase + EditorImage.Size);
            return new AssemblerError(OutsideImage, line.Line, ColumnOf(result, line.Line), [TextArgument.Number("address", address)]);
        }
        return new AssemblerError(OutsideImage, 1, 1, [TextArgument.Number("address", result.Origin)]);
    }

    /// <summary>Where the instruction or the directive of a line starts; its first column otherwise.</summary>
    private static int ColumnOf(AssemblerResult result, int line)
    {
        foreach (var segment in result.Segments)
        {
            if (segment.Line == line && segment.Kind is SegmentKind.Mnemonic or SegmentKind.Directive)
                return segment.Column;
        }
        return 1;
    }
}
