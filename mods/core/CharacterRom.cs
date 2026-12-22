using System.Collections.Immutable;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The character generator ROM of the ST7066U-0A (the A00-type table the Newhaven NHD-0108BZ-RN-GBW carries), as data:
/// the block <c>20</c> to <c>7F</c>, where code <c>5C</c> is the yen sign and <c>7E</c> and <c>7F</c> are arrows. One line
/// per character code, in hex: the code, then the 5 dots of each of the 8 rows of its cell, lowest bit on the right; the
/// eighth row is the cursor's and is blank. Codes <c>00</c> to <c>0F</c> are the CGRAM and are not listed. A code that is
/// not listed shows as a blank cell: the block from <c>A0</c> (katakana, Greek letters, symbols) is not in the table yet.
/// </summary>
public static class CharacterRom
{
    /// <summary>How many rows of dots a cell has.</summary>
    public const int CellRows = 8;

    private const string Table = """
20 00 00 00 00 00 00 00 00
21 04 04 04 04 04 00 04 00
22 0A 0A 0A 00 00 00 00 00
23 0A 0A 1F 0A 1F 0A 0A 00
24 04 0F 14 0E 05 1E 04 00
25 18 19 02 04 08 13 03 00
26 0C 12 14 08 15 12 0D 00
27 0C 04 08 00 00 00 00 00
28 02 04 08 08 08 04 02 00
29 08 04 02 02 02 04 08 00
2A 00 04 15 0E 15 04 00 00
2B 00 04 04 1F 04 04 00 00
2C 00 00 00 00 0C 04 08 00
2D 00 00 00 1F 00 00 00 00
2E 00 00 00 00 00 0C 0C 00
2F 00 01 02 04 08 10 00 00
30 0E 11 13 15 19 11 0E 00
31 04 0C 04 04 04 04 0E 00
32 0E 11 01 02 04 08 1F 00
33 1F 02 04 02 01 11 0E 00
34 02 06 0A 12 1F 02 02 00
35 1F 10 1E 01 01 11 0E 00
36 06 08 10 1E 11 11 0E 00
37 1F 01 02 04 08 08 08 00
38 0E 11 11 0E 11 11 0E 00
39 0E 11 11 0F 01 02 0C 00
3A 00 0C 0C 00 0C 0C 00 00
3B 00 0C 0C 00 0C 04 08 00
3C 02 04 08 10 08 04 02 00
3D 00 00 1F 00 1F 00 00 00
3E 08 04 02 01 02 04 08 00
3F 0E 11 01 02 04 00 04 00
40 0E 11 01 0D 15 15 0E 00
41 0E 11 11 11 1F 11 11 00
42 1E 11 11 1E 11 11 1E 00
43 0E 11 10 10 10 11 0E 00
44 1C 12 11 11 11 12 1C 00
45 1F 10 10 1E 10 10 1F 00
46 1F 10 10 1E 10 10 10 00
47 0E 11 10 17 11 11 0F 00
48 11 11 11 1F 11 11 11 00
49 0E 04 04 04 04 04 0E 00
4A 07 02 02 02 02 12 0C 00
4B 11 12 14 18 14 12 11 00
4C 10 10 10 10 10 10 1F 00
4D 11 1B 15 15 11 11 11 00
4E 11 11 19 15 13 11 11 00
4F 0E 11 11 11 11 11 0E 00
50 1E 11 11 1E 10 10 10 00
51 0E 11 11 11 15 12 0D 00
52 1E 11 11 1E 14 12 11 00
53 0F 10 10 0E 01 01 1E 00
54 1F 04 04 04 04 04 04 00
55 11 11 11 11 11 11 0E 00
56 11 11 11 11 11 0A 04 00
57 11 11 11 15 15 15 0A 00
58 11 11 0A 04 0A 11 11 00
59 11 11 11 0A 04 04 04 00
5A 1F 01 02 04 08 10 1F 00
5B 0E 08 08 08 08 08 0E 00
5C 11 11 0A 1F 04 1F 04 00
5D 0E 02 02 02 02 02 0E 00
5E 04 0A 11 00 00 00 00 00
5F 00 00 00 00 00 00 1F 00
60 08 04 02 00 00 00 00 00
61 00 00 0E 01 0F 11 0F 00
62 10 10 16 19 11 11 1E 00
63 00 00 0E 10 10 11 0E 00
64 01 01 0D 13 11 11 0F 00
65 00 00 0E 11 1F 10 0E 00
66 06 09 08 1C 08 08 08 00
67 00 0F 11 11 0F 01 0E 00
68 10 10 16 19 11 11 11 00
69 04 00 0C 04 04 04 0E 00
6A 02 00 06 02 02 12 0C 00
6B 10 10 12 14 18 14 12 00
6C 0C 04 04 04 04 04 0E 00
6D 00 00 1A 15 15 11 11 00
6E 00 00 16 19 11 11 11 00
6F 00 00 0E 11 11 11 0E 00
70 00 00 1E 11 1E 10 10 00
71 00 00 0D 13 0F 01 01 00
72 00 00 16 19 10 10 10 00
73 00 00 0F 10 0E 01 1E 00
74 08 08 1C 08 08 09 06 00
75 00 00 11 11 11 13 0D 00
76 00 00 11 11 11 0A 04 00
77 00 00 11 11 15 15 0A 00
78 00 00 11 0A 04 0A 11 00
79 00 00 11 11 0F 01 0E 00
7A 00 00 1F 02 04 08 1F 00
7B 02 04 04 08 04 04 02 00
7C 04 04 04 04 04 04 04 00
7D 08 04 04 02 04 04 08 00
7E 00 04 02 1F 02 04 00 00
7F 00 04 08 1F 08 04 00 00
""";

    /// <summary>The dots of the 256 codes, 8 rows each, 5 bits a row.</summary>
    public static ImmutableArray<byte> Dots { get; } = Parse();

    private static ImmutableArray<byte> Parse()
    {
        var rom = new byte[256 * CellRows];
        foreach (var line in Table.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = line.Trim().Split(' ');
            var code = Convert.ToInt32(fields[0], 16);
            for (var row = 0; row < CellRows; row++)
                rom[code * CellRows + row] = Convert.ToByte(fields[1 + row], 16);
        }
        return [.. rom];
    }
}
