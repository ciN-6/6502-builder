using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Tests;

public sealed class LocalizerTests
{
    [Fact]
    public void A_key_reads_its_text_in_the_current_language()
    {
        var localizer = new Localizer();
        localizer.AddTable("en", """{ "core.ui.menu.quit": "Quit" }""");

        Assert.Equal("Quit", localizer["core.ui.menu.quit"]);
    }

    [Fact]
    public void On_a_conflict_the_table_of_the_last_mod_loaded_wins()
    {
        var localizer = new Localizer();
        localizer.AddTable("en", """{ "core.part.kind.wire": "Wire", "core.part.kind.chip": "Chip" }""");
        localizer.AddTable("en", """{ "core.part.kind.wire": "Jumper" }""");

        Assert.Equal("Jumper", localizer["core.part.kind.wire"]);
        Assert.Equal("Chip", localizer["core.part.kind.chip"]);
    }

    [Fact]
    public void A_key_missing_in_the_current_language_falls_back_to_English()
    {
        var localizer = new Localizer();
        localizer.AddTable("en", """{ "core.ui.menu.quit": "Quit", "core.ui.menu.new-career": "New career" }""");
        localizer.AddTable("fr", """{ "core.ui.menu.quit": "Quitter" }""");

        localizer.Language = "fr";

        Assert.Equal("Quitter", localizer["core.ui.menu.quit"]);
        Assert.Equal("New career", localizer["core.ui.menu.new-career"]);
    }

    [Fact]
    public void A_key_missing_in_English_too_shows_as_the_key_itself()
    {
        var localizer = new Localizer();
        localizer.AddTable("en", """{ "core.ui.menu.quit": "Quit" }""");

        localizer.Language = "fr";

        Assert.Equal("core.ui.unknown", localizer["core.ui.unknown"]);
    }

    [Fact]
    public void The_tables_of_a_mod_come_from_its_lang_folder_one_file_per_language()
    {
        using var mods = new TemporaryFolder();
        mods.Write("core/lang/en.json", """{ "core.ui.menu.quit": "Quit" }""");
        mods.Write("core/lang/fr.json", """{ "core.ui.menu.quit": "Quitter" }""");
        mods.Write("other/lang/en.json", """{ "core.ui.menu.quit": "Leave" }""");
        var localizer = new Localizer();

        localizer.AddModTables(Path.Combine(mods.Path, "core"));
        localizer.AddModTables(Path.Combine(mods.Path, "other"));

        Assert.Equal("Leave", localizer["core.ui.menu.quit"]);
        localizer.Language = "fr";
        Assert.Equal("Quitter", localizer["core.ui.menu.quit"]);
    }
}
