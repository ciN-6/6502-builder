// PROTOTYPE, jetable. Traduction côté vue : le cœur ne fournit que des clés et des arguments typés.
using System.Globalization;
using Godot;
using Proto.Core;

namespace Proto.View;

public static class I18n
{
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(TranslationServer.GetLocale().Split('_')[0]);

    public static string T(string key) => TranslationServer.Translate(key).ToString();

    public static string T(string key, params (string Name, object Value)[] args)
    {
        string text = T(key);
        foreach (var (name, value) in args)
            text = text.Replace("{" + name + "}", Convert.ToString(value, Culture));
        return text;
    }

    public static string Format(Message message)
    {
        string text = T(message.Key);
        foreach (var arg in message.Args)
            text = text.Replace("{" + arg.Name + "}", arg.Kind switch
            {
                ArgKind.Key => T(arg.Text),
                ArgKind.Hz => Hz(arg.Number),
                _ => arg.Text,
            });
        return text;
    }

    public static string Hz(double hz) => hz switch
    {
        >= 999_500 => (hz / 1e6).ToString("0.00", Culture) + " MHz",
        >= 999.5 => (hz / 1e3).ToString("0.00", Culture) + " kHz",
        _ => hz.ToString("0.0", Culture) + " Hz",
    };
}
