// PROTOTYPE, jetable. Bureau : une fenêtre et un thread de simulation ; navigateur : une seule vue, simulation coopérative.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace AvaloniaVue;

public partial class App : Application
{
    public static Options Options { get; set; } = new([]);

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        Tr.I.Language = Options.Get("locale", "en");
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new Window
            {
                Title = "View / logic boundary — Avalonia (PROTOTYPE)",
                Width = 1320, Height = 760,
                Content = new MainView(threaded: true),
            };
        else if (ApplicationLifetime is ISingleViewApplicationLifetime single)
            single.MainView = new MainView(threaded: false);
        base.OnFrameworkInitializationCompleted();
    }
}

/// Arguments « --nom=valeur » pour les captures et mesures automatiques.
public sealed class Options(string[] args)
{
    readonly Dictionary<string, string> _values = args
        .Select(a => a.TrimStart('-').Split('=', 2))
        .ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "");

    public bool Has(string name) => _values.ContainsKey(name);
    public string Get(string name, string fallback) => _values.GetValueOrDefault(name, fallback);
    public double Number(string name, double fallback) =>
        _values.TryGetValue(name, out var v) ? double.Parse(v, System.Globalization.CultureInfo.InvariantCulture) : fallback;
    public void Remove(string name) => _values.Remove(name);
}
