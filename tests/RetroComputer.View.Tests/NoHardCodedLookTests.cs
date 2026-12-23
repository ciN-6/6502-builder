using System.Text.RegularExpressions;

namespace RetroComputer.View.Tests;

/// <summary>
/// The guard of the retro look (spec #343): outside the Workbench's drawing, a view takes every colour from a
/// Palette role and has square corners. A view that writes a colour or rounds a corner would not follow the
/// player's Palette, or would break the look.
/// </summary>
public sealed partial class NoHardCodedLookTests
{
    [Fact]
    public void No_view_writes_a_colour_or_a_rounded_corner()
    {
        var offences = Scan(ViewFiles()).ToList();
        Assert.True(offences.Count == 0, "Hard-coded look in views:\n" + string.Join("\n", offences));
    }

    [Fact]
    public void The_guard_sees_a_colour_and_a_rounded_corner()
    {
        Assert.NotEmpty(Offences("a.axaml", "<Border Background=\"#FF0000\" />"));
        Assert.NotEmpty(Offences("a.axaml", "<Border Background=\"Red\" />"));
        Assert.NotEmpty(Offences("a.axaml", "<Border CornerRadius=\"4\" />"));
        Assert.NotEmpty(Offences("a.cs", "var c = Color.Parse(\"#123456\");"));
        Assert.NotEmpty(Offences("a.cs", "var c = Color.FromRgb(1, 2, 3);"));
        Assert.NotEmpty(Offences("a.cs", "b.Background = Brushes.Red;"));
        Assert.NotEmpty(Offences("a.cs", "b.CornerRadius = new CornerRadius(4);"));
        Assert.Empty(Offences("a.axaml", "<Border Background=\"{StaticResource TextBrush}\" CornerRadius=\"0\" />"));
        Assert.Empty(Offences("a.axaml", "<Border Background=\"Transparent\" />"));
        Assert.Empty(Offences("a.cs", "b.Background = Brushes.Transparent; b.CornerRadius = new CornerRadius(0);"));
    }

    private static IEnumerable<string> Scan(IEnumerable<string> files) =>
        files.SelectMany(file => Offences(file, File.ReadAllText(file)));

    private static IEnumerable<string> Offences(string file, string text)
    {
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            // The Workbench's own background, the one colour outside the Palettes.
            if (line.Contains("x:Key=\"WorkbenchBrush\""))
            {
                continue;
            }

            if (line.TrimStart().StartsWith("//") || line.TrimStart().StartsWith("///") || line.TrimStart().StartsWith("<!--"))
            {
                continue;
            }

            if (Hex().IsMatch(line) || ColorCall().IsMatch(line) || NamedColor().IsMatch(line)
                || NamedBrush().IsMatch(line) || XamlColorName().IsMatch(line) || Corner().IsMatch(line))
            {
                yield return $"{file}:{i + 1}: {line.Trim()}";
            }
        }
    }

    private static IEnumerable<string> ViewFiles()
    {
        var view = Path.Combine(Root(), "src", "RetroComputer.View");
        return Directory.EnumerateFiles(view, "*.*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".axaml") || path.EndsWith(".cs"))
            .Where(path =>
            {
                var relative = Path.GetRelativePath(view, path).Replace('\\', '/');
                return !relative.StartsWith("obj/") && !relative.StartsWith("bin/")
                    // The Workbench's drawing keeps its own colours (spec #343).
                    && !relative.StartsWith("Workbenches/")
                    // The one place the Palettes' colours are written.
                    && relative != "Look/PaletteColors.cs";
            });
    }

    private static string Root()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "RetroComputer.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new DirectoryNotFoundException($"RetroComputer.slnx not found above {AppContext.BaseDirectory}.");
    }

    // "#RGB", "#RRGGBB" or "#AARRGGBB" in a string.
    [GeneratedRegex("\"#[0-9A-Fa-f]{3,8}\"")]
    private static partial Regex Hex();

    [GeneratedRegex(@"\b(Color\.(Parse|FromRgb|FromArgb|FromUInt32)|new\s+Color\s*\()")]
    private static partial Regex ColorCall();

    [GeneratedRegex(@"\bColors\.(?!Transparent\b)\w+")]
    private static partial Regex NamedColor();

    // Avalonia's Brushes.Red; the view's own Brushes (the Palette's) has no colour members but Apply and Changed.
    [GeneratedRegex(@"\bBrushes\.(?!Transparent\b|Apply\b|Changed\b|GetOrAdd\b)\w+")]
    private static partial Regex NamedBrush();

    // Background="Red", Foreground="White"...: a colour name, not a {markup extension}, not Transparent.
    [GeneratedRegex(@"\b(Background|Foreground|BorderBrush|Fill|Stroke|Color|CaretBrush|SelectionBrush)=""(?!Transparent"")[A-Za-z]\w*""")]
    private static partial Regex XamlColorName();

    // A CornerRadius other than 0 (axaml attribute, setter, or constructor).
    [GeneratedRegex(@"CornerRadius(=""|""\s+Value="")(?!0[""\s,]|0\s*""|0\.0)[^""]+""|new\s+CornerRadius\s*\((?!\s*0\s*[,)])")]
    private static partial Regex Corner();
}
