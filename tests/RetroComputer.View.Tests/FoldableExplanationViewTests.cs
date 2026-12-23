using RetroComputer.View.Look;
using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Headless;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Explanations;
using RetroComputer.View.Explanations;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>An <see cref="ExplanationView"/> in foldable mode: the Sections of a document, opened and closed one by one.</summary>
public sealed class FoldableExplanationViewTests
{
    private static Heading H(int level, string text) => new(level, [new PlainText(text)]);

    private static Paragraph P(string text) => new([new PlainText(text)]);

    private static readonly ExplanationDocument Doc = new([
        H(1, "Title"), P("Intro"),
        H(2, "First"), P("one"), new ExplanationList(true, 3, [new ListItem([P("third")])]),
        H(2, "Second"), P("two"),
    ]);

    private static (Window window, ExplanationView view) Show(bool foldable, ExplanationDocument? doc = null, ImmutableSortedSet<int>? open = null)
    {
        var view = new ExplanationView { AreSectionsFoldable = foldable, OpenSections = open ?? [], Document = doc ?? Doc };
        var window = new Window { Content = view, Width = 400, Height = 600 };
        window.Show();
        Render();
        return (window, view);
    }

    private static IEnumerable<Button> Toggles(ExplanationView view) => view.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("section-toggle"));

    private static IEnumerable<Control> Bodies(ExplanationView view) => view.GetVisualDescendants().OfType<Control>().Where(c => c.Classes.Contains("section-body"));

    [AvaloniaFact]
    public void Closed_sections_hide_their_body_and_the_intro_stays_shown()
    {
        var (_, view) = Show(true, open: [0]);

        Assert.Equal(["heading1", "paragraph"], view.Blocks.Take(2).Select(b => b.Classes.Single()));
        var bodies = Bodies(view).ToList();
        Assert.Equal([true, false], bodies.Select(b => b.IsVisible));
        var marks = Toggles(view).Select(b => b.GetVisualDescendants().OfType<Icon>().Single(t => t.Classes.Contains("mark")).IsOn);
        Assert.Equal([true, false], marks);
        Assert.Equal(["First", "Second"], Toggles(view).Select(b => b.GetVisualDescendants().OfType<ExplanationTextBlock>().Single().PlainText));
    }

    [AvaloniaFact]
    public void A_document_without_a_second_level_heading_is_shown_entirely()
    {
        var (_, view) = Show(true, new ExplanationDocument([H(1, "T"), P("a"), P("b")]));

        Assert.Equal(3, view.Blocks.Count);
        Assert.Empty(Toggles(view));
    }

    [AvaloniaFact]
    public void Clicking_a_header_toggles_its_section_and_tells_the_rank()
    {
        var (window, view) = Show(true, open: [0]);
        var toggled = new List<(int, bool)>();
        view.SectionToggled += (_, e) => toggled.Add((e.Rank, e.Open));

        Click(window, Toggles(view).ElementAt(1));
        Assert.Equal([(1, true)], toggled);
        Assert.True(Bodies(view).ElementAt(1).IsVisible);

        Click(window, Toggles(view).ElementAt(0));
        Assert.Equal((0, false), toggled[1]);
        Assert.False(Bodies(view).ElementAt(0).IsVisible);
        Assert.True(Bodies(view).ElementAt(1).IsVisible);
    }

    [AvaloniaFact]
    public void The_keyboard_toggles_a_section_with_Enter_and_Space()
    {
        var (window, view) = Show(true, open: []);
        var second = Toggles(view).ElementAt(1);
        Assert.True(second.Focusable);

        second.Focus();
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Render();
        Assert.True(Bodies(view).ElementAt(1).IsVisible);

        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        Render();
        Assert.False(Bodies(view).ElementAt(1).IsVisible);
    }

    [AvaloniaFact]
    public void Changing_OpenSections_refreshes_the_display()
    {
        var (_, view) = Show(true, open: [0]);

        view.OpenSections = ImmutableSortedSet.Create(1);
        Render();

        Assert.Equal([false, true], Bodies(view).Select(b => b.IsVisible));
    }

    private static IEnumerable<bool> Marks(ExplanationView view) =>
        Toggles(view).Select(b => b.GetVisualDescendants().OfType<Icon>().Single(t => t.Classes.Contains("mark")).IsOn);

    [AvaloniaFact]
    public void Changing_OpenSections_keeps_the_same_controls_and_updates_visibility_and_marks()
    {
        var (_, view) = Show(true, open: [0]);
        var bodies = Bodies(view).ToList();
        var toggles = Toggles(view).ToList();
        var blocks = view.Blocks.ToList();

        view.OpenSections = ImmutableSortedSet.Create(1);
        Render();

        Assert.Equal(bodies, Bodies(view).ToList());
        Assert.Equal(toggles, Toggles(view).ToList());
        Assert.Equal(blocks, view.Blocks.ToList());
        Assert.Equal([false, true], bodies.Select(b => b.IsVisible));
        Assert.Equal([false, true], Marks(view));
    }

    [AvaloniaFact]
    public void Clicking_a_header_flips_its_mark()
    {
        var (window, view) = Show(true, open: [0]);

        Click(window, Toggles(view).ElementAt(0));
        Assert.Equal([false, false], Marks(view));

        Click(window, Toggles(view).ElementAt(1));
        Assert.Equal([false, true], Marks(view));
    }

    [AvaloniaFact]
    public void Lists_inside_a_section_keep_their_numbering()
    {
        var (_, view) = Show(true, open: [0]);

        var marker = view.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("marker"));
        Assert.Equal("3.", marker.Text);
    }

    [AvaloniaFact]
    public void Without_foldable_mode_the_blocks_are_flat_as_before()
    {
        var (_, view) = Show(false);

        Assert.Equal(["heading1", "paragraph", "heading2", "paragraph", "list", "heading2", "paragraph"], view.Blocks.Select(b => b.Classes.Single()));
        Assert.Empty(Toggles(view));
    }
}
