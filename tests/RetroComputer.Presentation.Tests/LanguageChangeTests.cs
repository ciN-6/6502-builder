using System.ComponentModel;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Tests;

/// <summary>Switching language re-translates everything already shown.</summary>
public sealed class LanguageChangeTests
{
    private static Localizer EnglishAndFrench()
    {
        var localizer = new Localizer();
        localizer.AddTable("en", """{ "core.test.clock": "Clock at {freq}", "core.ui.menu.quit": "Quit" }""");
        localizer.AddTable("fr", """{ "core.test.clock": "Horloge à {freq}", "core.ui.menu.quit": "Quitter" }""");
        return localizer;
    }

    private static List<string?> Notifications(INotifyPropertyChanged source)
    {
        var names = new List<string?>();
        source.PropertyChanged += (_, e) => names.Add(e.PropertyName);
        return names;
    }

    [Fact]
    public void Switching_language_notifies_the_indexer_as_Item()
    {
        var localizer = EnglishAndFrench();
        var notified = Notifications(localizer);

        localizer.Language = "fr";

        Assert.Contains("Item[]", notified);
        Assert.Equal("Quitter", localizer["core.ui.menu.quit"]);
    }

    [Fact]
    public void Setting_the_same_language_again_notifies_nothing()
    {
        var localizer = EnglishAndFrench();
        var notified = Notifications(localizer);

        localizer.Language = "en";

        Assert.Empty(notified);
    }

    [Fact]
    public void A_message_is_formatted_again_when_the_language_changes()
    {
        var localizer = EnglishAndFrench();
        var text = new MessageText(localizer,
            new Message("core.test.clock", MessageArgument.Quantity("freq", 1_000_000, Unit.Hertz)));
        var notified = Notifications(text);
        Assert.Equal("Clock at 1.00 MHz", text.Text);

        localizer.Language = "fr";

        Assert.Equal([nameof(MessageText.Text)], notified);
        Assert.Equal("Horloge à 1,00 MHz", text.Text);
    }
}
