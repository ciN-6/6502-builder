// PROTOTYPE, jetable. Arguments par l'URL : ?arg=--speed=2000000&arg=--locale=fr ; ?arg=--bench mesure la simulation seule.
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Browser;
using AvaloniaVue;

[assembly: SupportedOSPlatform("browser")]

App.Options = new Options(args.Where(a => a.StartsWith("--")).ToArray());
if (App.Options.Has("bench"))
{
    App.Options.Remove("bench");
    var results = new List<string>();
    for (int i = 0; i < 3; i++) results.Add(MainView.Benchmark(2).ToString("0"));
    Js.Log("BENCH browser " + string.Join(" ", results) + " cycles/s");
    Js.Store("bench", string.Join(" ", results));
}
await AppBuilder.Configure<App>().WithInterFont().StartBrowserAppAsync("out");

static partial class Js
{
    [JSImport("globalThis.console.log")]
    public static partial void Log(string text);

    [JSImport("globalThis.localStorage.setItem")]
    public static partial void Store(string key, string value);
}
