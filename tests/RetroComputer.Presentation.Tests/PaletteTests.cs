using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Look;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.Presentation.Tests;

/// <summary>The player's Palette: the four the game has, the one shown, the next one, and who keeps it.</summary>
public sealed class PaletteTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void The_game_has_four_palettes_Atelier_first()
    {
        Assert.Equal(["atelier", "c64", "amber", "green"], Palettes.All.Select(palette => palette.Id));
        Assert.Equal("atelier", Palettes.Default.Id);
        Assert.Equal(GameSettings.DefaultPalette, Palettes.Default.Id);
        Assert.All(Palettes.All, palette => Assert.StartsWith("core.ui.palette.", palette.NameKey));
    }

    [Theory]
    [InlineData("atelier", "c64")]
    [InlineData("c64", "amber")]
    [InlineData("amber", "green")]
    [InlineData("green", "atelier")]
    public void The_next_palette_follows_the_list_and_wraps_around(string current, string next) =>
        Assert.Equal(next, Palettes.Next(Palettes.Resolve(current)).Id);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("mod.green")]
    public void An_absent_or_unknown_palette_is_Atelier(string? id) => Assert.Equal("atelier", Palettes.Resolve(id).Id);

    [Fact]
    public void The_setting_starts_on_the_saved_palette_and_cycles_and_tells_when_it_changes()
    {
        var setting = new PaletteSetting("c64");
        var changes = new List<string>();
        setting.Changed += (_, _) => changes.Add(setting.Current.Id);

        Assert.Equal("c64", setting.Current.Id);
        setting.Next();
        setting.Next();
        setting.Next();
        setting.Select("atelier");
        setting.Select("atelier");
        setting.Select("nothing");

        Assert.Equal(["amber", "green", "atelier"], changes);
        Assert.Equal("atelier", setting.Current.Id);
    }

    [Fact]
    public void The_shell_reads_the_palette_from_the_settings_and_saves_a_change_without_touching_the_rest()
    {
        var data = new DataFolder(_folder.Path);
        data.SaveSettings(new GameSettings("fr", 5, new Dictionary<string, int> { ["core.inventory"] = 150 }, "amber"));
        var shell = new ShellViewModel(new Localizer(), () => { }, data: data);

        Assert.Equal("amber", shell.Palette.Current.Id);
        shell.Palette.Next();
        Assert.Equal("green", shell.Palette.Current.Id);
        shell.Palette.Next();

        var saved = data.LoadSettings();
        Assert.Equal("atelier", saved.Palette);
        Assert.Equal("fr", saved.Language);
        Assert.Equal(150, saved.PanelZooms["core.inventory"]);
    }

    [Fact]
    public void A_shell_with_no_data_folder_shows_Atelier()
    {
        Assert.Equal("atelier", new ShellViewModel(new Localizer(), () => { }).Palette.Current.Id);
    }
}
