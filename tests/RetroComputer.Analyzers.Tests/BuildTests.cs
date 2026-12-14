using System.Diagnostics;

namespace RetroComputer.Analyzers.Tests;

/// <summary>
/// The analyzer is wired into the real projects: building the engine or the core mod with an
/// unseeded <c>System.Random</c> in it fails.
/// </summary>
/// <remarks>
/// Each test builds the project with <c>dotnet build</c> into its own temporary artifacts folder,
/// so the repository's outputs are untouched, and slips one more source file into it through
/// <c>CustomBeforeMicrosoftCommonTargets</c>.
/// </remarks>
public sealed class BuildTests
{
    [Theory]
    [InlineData("src/RetroComputer.Simulation/RetroComputer.Simulation.csproj")]
    [InlineData("mods/core/RetroComputer.Mods.Core.csproj")]
    public void Building_with_an_unseeded_Random_fails(string project)
    {
        var name = Path.GetFileNameWithoutExtension(project);
        var folder = Directory.CreateTempSubdirectory("determinism-build-").FullName;
        try
        {
            var source = Path.Combine(folder, "UnseededRandom.cs");
            File.WriteAllText(source,
                """
                internal static class UnseededRandom
                {
                    internal static object Create() => new System.Random();
                }
                """);

            var targets = Path.Combine(folder, "AddSource.targets");
            File.WriteAllText(targets,
                $"""
                <Project>
                  <ItemGroup Condition="'$(MSBuildProjectName)' == '{name}'">
                    <Compile Include="{source}" />
                  </ItemGroup>
                </Project>
                """);

            var (exitCode, output) = Dotnet(
                "build", Path.Combine(RepositoryRoot(), project),
                "--artifacts-path", Path.Combine(folder, "artifacts"),
                "--disable-build-servers",
                $"-p:CustomBeforeMicrosoftCommonTargets={targets}");

            Assert.NotEqual(0, exitCode);
            Assert.Contains("UnseededRandom.cs(3,40): error RCD0001", output);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static (int ExitCode, string Output) Dotnet(params string[] arguments)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = RepositoryRoot(),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        // The test may itself run under MSBuild, whose variables would steer the inner build.
        foreach (var variable in start.Environment.Keys.Where(key => key.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase)).ToList())
            start.Environment.Remove(variable);

        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        Assert.True(process.WaitForExit(TimeSpan.FromMinutes(5)), "dotnet build did not finish in 5 minutes.");

        return (process.ExitCode, output + error.Result);
    }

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
