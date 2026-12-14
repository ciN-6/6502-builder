using System.Linq.Expressions;
using Avalonia;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.View.Localization;

/// <summary>
/// <c>{l:T key}</c> in XAML: a static text, bound to the <see cref="Localizer"/>'s indexer, so it
/// re-translates itself when the language changes (notified as <c>Item[]</c>).
/// </summary>
public sealed class TExtension(string key) : MarkupExtension
{
    public string Key { get; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var localizer = (Application.Current as App)?.Localizer
            ?? throw new InvalidOperationException("{l:T} needs the running App and its Localizer.");

        // localizer => localizer[Key], with the key as a constant of the compiled path.
        var source = Expression.Parameter(typeof(Localizer), "localizer");
        var text = Expression.Lambda<Func<Localizer, string>>(
            Expression.Property(source, "Item", Expression.Constant(Key)), source);

        return CompiledBinding.Create(text, source: localizer, mode: BindingMode.OneWay);
    }
}
