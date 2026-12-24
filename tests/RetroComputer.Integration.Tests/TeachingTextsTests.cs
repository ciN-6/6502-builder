using System.Text.Json;
using System.Text.RegularExpressions;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The texts that teach (tech explanations, Hints and Datasheets) read as the documents of a real workshop: they never
/// mention Ben Eater, a video, the game or a simulation.
/// </summary>
public sealed partial class TeachingTextsTests
{
    /// <summary>The messages of the application itself, which may speak of the game.</summary>
    private static readonly string[] ApplicationMessages = ["core.ui.menu.career-newer", "core.rejected.save-newer"];

    /// <summary>"Jeu d'instructions" is the French for instruction set, not the game.</summary>
    [GeneratedRegex(@"\b(Eater|vid[eé]os?|games?|jeux?(?!\s+d['’]instructions)|simul\w*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Mention();

    [Theory]
    [InlineData("In the\ngame, the chip writes.")]
    [InlineData("Le jeu ne donne aucun délai.")]
    [InlineData("La vidéo du montage l'appelle CS.")]
    [InlineData("They are drawn and not simulated yet.")]
    [InlineData("Ben Eater's build.")]
    public void A_mention_is_found(string text) => Assert.Matches(Mention(), text);

    [Theory]
    [InlineData("Le jeu d'instructions du processeur.")]
    [InlineData("Le jeu\nd’instructions.")]
    public void The_instruction_set_is_not_a_mention(string text) => Assert.DoesNotMatch(Mention(), text);

    [Fact]
    public void No_explanation_Hint_or_Datasheet_of_core_mentions_the_game_a_simulation_or_the_video()
    {
        var lang = Path.Combine(CoreMod.Loaded.Mods.Single(mod => mod.Id == "core").Folder, "lang");

        var files = Directory.EnumerateFiles(lang, "*.md", SearchOption.AllDirectories)
            .Select(file => (Where: Path.GetRelativePath(lang, file), Text: File.ReadAllText(file)));
        var strings = Directory.EnumerateFiles(lang, "*.json")
            .SelectMany(file => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file))!
                .Where(text => !ApplicationMessages.Contains(text.Key))
                .Select(text => (Where: $"{Path.GetFileName(file)} {text.Key}", Text: text.Value)));
        var mentions = files.Concat(strings)
            .SelectMany(each => Mention().Matches(each.Text).Select(match => $"{each.Where}: {Around(each.Text, match)}"));

        Assert.Empty(mentions);
    }

    private static string Around(string text, Match match)
    {
        var start = Math.Max(0, match.Index - 40);
        return text[start..Math.Min(text.Length, match.Index + match.Length + 40)].ReplaceLineEndings(" ");
    }
}
