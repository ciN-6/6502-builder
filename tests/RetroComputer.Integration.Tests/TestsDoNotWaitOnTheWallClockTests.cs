using System.Text.RegularExpressions;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// Tests never wait on the wall clock (AGENTS.md): they advance simulated time or step the logic. A slow runner turns a
/// wall-clock wait into a failure that has nothing to do with the code.
/// </summary>
public sealed partial class TestsDoNotWaitOnTheWallClockTests
{
    /// <summary>Paths, relative to the repository root with forward slashes, allowed to name the banned symbols, each with its reason.</summary>
    private static readonly (string Path, string Reason)[] Allowed =
    [
        // The guard names the banned symbols to look for them.
        ("tests/RetroComputer.Integration.Tests/TestsDoNotWaitOnTheWallClockTests.cs", "the guard's own file"),
        // The analyzer tests name the banned symbols as text, as sources to analyse.
        ("tests/RetroComputer.Analyzers.Tests/", "names the banned symbols as text"),
        // These run the real logic thread on purpose, to test the three channels.
        ("tests/RetroComputer.Integration.Tests/ThreeChannelTests.cs", "runs the real logic thread to test the channels"),
        ("tests/RetroComputer.Integration.Tests/FakeClient.cs", "runs the real logic thread to test the channels"),
    ];

    [GeneratedRegex(
        @"Thread\.Sleep|Task\.Delay|DateTime\.(Now|UtcNow|Today)\b|DateTimeOffset\.(Now|UtcNow)\b|\bStopwatch\b|Environment\.TickCount|TimeProvider\.System\b")]
    private static partial Regex Banned();

    /// <summary>The view tests step the logic with <c>new SteppedLogic()</c>: a real logic thread runs on the wall clock, which <c>Ui.Until</c> cannot wait for.</summary>
    [GeneratedRegex(@"StartLogicThread\(")]
    private static partial Regex RealLogicThread();

    private const string ViewTests = "tests/RetroComputer.View.Tests/";

    [Fact]
    public void No_test_waits_on_the_wall_clock()
    {
        var root = RepositoryRoot();

        var hits = Scan(Directory.EnumerateFiles(Path.Combine(root, "tests"), "*.cs", SearchOption.AllDirectories)
            .Select(file => (Relative: Path.GetRelativePath(root, file).Replace('\\', '/'), Lines: File.ReadAllLines(file))));

        Assert.True(hits.Count == 0, "Tests wait on the wall clock:\n" + string.Join('\n', hits));
    }

    [Fact]
    public void The_scanner_flags_a_banned_line_and_ignores_an_allowed_path()
    {
        string[] lines = ["var a = 1;", "        Thread.Sleep(100);"];

        var flagged = Scan([("tests/Some.Tests/SomeTests.cs", lines)]);
        var ignored = Scan([("tests/RetroComputer.Analyzers.Tests/SomeTests.cs", lines)]);

        Assert.Equal(["tests/Some.Tests/SomeTests.cs:2"], flagged);
        Assert.Empty(ignored);
    }

    [Fact]
    public void The_scanner_flags_a_real_logic_thread_in_a_view_test_only()
    {
        string[] lines = ["    private readonly LogicThread _logic = CurrentApp.StartLogicThread();"];

        var flagged = Scan([("tests/RetroComputer.View.Tests/SomeViewTests.cs", lines)]);
        var ignored = Scan([("tests/RetroComputer.Integration.Tests/SomeTests.cs", lines)]);

        Assert.Equal(["tests/RetroComputer.View.Tests/SomeViewTests.cs:1"], flagged);
        Assert.Empty(ignored);
    }

    private static List<string> Scan(IEnumerable<(string Relative, string[] Lines)> files)
    {
        var hits = new List<string>();
        foreach (var (relative, lines) in files)
        {
            if (IsSkipped(relative)) continue;
            for (var index = 0; index < lines.Length; index++)
            {
                if (Banned().IsMatch(lines[index])
                    || (relative.StartsWith(ViewTests, StringComparison.Ordinal) && RealLogicThread().IsMatch(lines[index])))
                    hits.Add($"{relative}:{index + 1}");
            }
        }

        return hits;
    }

    private static bool IsSkipped(string relative) =>
        relative.Split('/').Any(part => part is "bin" or "obj")
        || Allowed.Any(allowed => relative.StartsWith(allowed.Path, StringComparison.Ordinal));

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "RetroComputer.slnx")))
                return folder.FullName;
        }

        throw new DirectoryNotFoundException($"RetroComputer.slnx not found above {AppContext.BaseDirectory}.");
    }
}
