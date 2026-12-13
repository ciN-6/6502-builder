// PROTOTYPE, jetable. Traduction côté vue : le cœur ne fournit que des clés et des arguments typés.
// Les textes statiques se lient à Tr.I[clé] et se retraduisent seuls au changement de langue (notification « Item[] »).
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using Proto.Core;

namespace AvaloniaVue;

public sealed class Tr : INotifyPropertyChanged
{
    public static readonly Tr I = new();
    readonly Dictionary<string, string[]> _table = [];
    readonly string[] _languages;
    int _language;

    Tr()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("messages.csv")!;
        using var reader = new StreamReader(stream);
        var header = ParseLine(reader.ReadLine()!);
        _languages = header[1..];
        while (reader.ReadLine() is { } line)
            if (line.Length > 0) { var cells = ParseLine(line); _table[cells[0]] = cells[1..]; }
    }

    static string[] ParseLine(string line)
    {
        var cells = new List<string>();
        var cell = new System.Text.StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else cell.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(cell.ToString()); cell.Clear(); }
            else cell.Append(c);
        }
        cells.Add(cell.ToString());
        return [.. cells];
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? LanguageChanged;

    public string Language
    {
        get => _languages[_language];
        set
        {
            int index = Array.IndexOf(_languages, value);
            if (index < 0 || index == _language) return;
            _language = index;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
            LanguageChanged?.Invoke();
        }
    }

    public CultureInfo Culture => CultureInfo.GetCultureInfo(Language + "-CA");

    public string this[string key] => _table.TryGetValue(key, out var row) && row[_language].Length > 0 ? row[_language] : key;

    public string T(string key, params (string Name, object Value)[] args)
    {
        string text = this[key];
        foreach (var (name, value) in args)
            text = text.Replace("{" + name + "}", Convert.ToString(value, Culture));
        return text;
    }

    public string Format(Message message)
    {
        string text = this[message.Key];
        foreach (var arg in message.Args)
            text = text.Replace("{" + arg.Name + "}", arg.Kind switch
            {
                ArgKind.Key => this[arg.Text],
                ArgKind.Hz => Hz(arg.Number),
                _ => arg.Text,
            });
        return text;
    }

    public string Hz(double hz) => hz switch
    {
        >= 999_500 => (hz / 1e6).ToString("0.00", Culture) + " MHz",
        >= 999.5 => (hz / 1e3).ToString("0.00", Culture) + " kHz",
        _ => hz.ToString("0.0", Culture) + " Hz",
    };
}

/// {v:T ui.title} dans le XAML : un texte statique qui suit la langue.
public sealed class TExtension(string key) : MarkupExtension
{
    public string Key { get; } = key;
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new ReflectionBinding($"[{Key}]") { Source = Tr.I, Mode = BindingMode.OneWay };
}
