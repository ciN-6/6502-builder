using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>Writes small mods of data files, with no assembly, into a folder of mods.</summary>
internal sealed class TestMods : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public string Path => _folder.Path;

    /// <summary>The contract version this game runs.</summary>
    public static string Contract => ContractVersion.Current.ToString(3);

    /// <summary>Writes <c>&lt;id&gt;/mod.json</c>.</summary>
    public void Mod(string id, string[]? dependencies = null, string? contract = null, string version = "1.0.0")
    {
        var deps = string.Join(", ", (dependencies ?? []).Select(dep => $"\"{dep}\""));
        _folder.Write($"{id}/mod.json",
            $$"""{ "id": "{{id}}", "version": "{{version}}", "contract": "{{contract ?? Contract}}", "dependencies": [{{deps}}] }""");
    }

    /// <summary>Writes a part with one push-pull pin, in an off-board module, as <c>&lt;mod&gt;/parts/&lt;file&gt;</c>.</summary>
    public string Part(string mod, string file, string id, decimal price = 1)
    {
        return _folder.Write($"{mod}/parts/{file}", $$"""
            {
              "id": "{{id}}",
              "nameKey": "{{id}}",
              "price": {{price.ToString(System.Globalization.CultureInfo.InvariantCulture)}},
              "package": { "kind": "module", "pins": 1 },
              "pins": [ { "name": "OUT", "kind": "push-pull" } ]
            }
            """);
    }

    /// <summary>Writes <c>&lt;mod&gt;/&lt;relativePath&gt;</c> as given.</summary>
    public string Write(string mod, string relativePath, string content) => _folder.Write($"{mod}/{relativePath}", content);

    public void Dispose()
    {
        try
        {
            _folder.Dispose();
        }
        catch (UnauthorizedAccessException) when (OperatingSystem.IsWindows())
        {
            // A mod's assembly stays loaded until the process ends, and Windows refuses to delete a loaded file: it is
            // left in the system's temporary folder.
        }
    }
}
