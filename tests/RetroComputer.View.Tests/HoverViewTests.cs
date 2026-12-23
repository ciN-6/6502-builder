using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Look;
using RetroComputer.Presentation.Panels;
using RetroComputer.View.Explanations;
using RetroComputer.View.Look;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>A button stays readable under the pointer and while pressed: its text stands out of what is behind it.</summary>
public sealed class HoverViewTests : IDisposable
{
    public void Dispose() => CurrentApp.Brushes.Apply(Palettes.Default);

    private static Color Of(PaletteRole role) => CurrentApp.Brushes[role].Color;

    private static Color Of(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

    private static Color Behind(Button button) =>
        Of(button.GetVisualDescendants().OfType<ContentPresenter>().First(presenter => presenter.Name == "PART_ContentPresenter").Background);

    private static void Hover(Window window, Control control)
    {
        window.MouseMove(Centre(window, control), RawInputModifiers.None);
        Render();
        Assert.True(control.IsPointerOver);
    }

    [AvaloniaTheory]
    [InlineData("atelier")]
    [InlineData("c64")]
    [InlineData("amber")]
    [InlineData("green")]
    public void The_title_of_a_section_stays_in_the_text_colour_on_the_panel_under_the_pointer_and_pressed(string palette)
    {
        CurrentApp.Brushes.Apply(Palettes.Resolve(palette));
        var view = new ExplanationView
        {
            AreSectionsFoldable = true,
            Document = new ExplanationDocument([new Heading(2, [new PlainText("Section")])]),
        };
        var window = new Window { Width = 400, Height = 200, Content = view };
        window.Show();
        Render();
        try
        {
            var header = view.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("section-toggle"));
            var title = header.GetVisualDescendants().OfType<ExplanationTextBlock>().Single();
            void Readable()
            {
                Assert.Equal(Colors.Transparent, Behind(header));
                Assert.Equal(Of(PaletteRole.Text), Of(title.Foreground));
            }

            Hover(window, header);
            Readable();

            window.MouseDown(Centre(window, header), MouseButton.Left);
            Render();
            Assert.Contains(":pressed", header.Classes);
            Readable();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(0xA9)]
    [InlineData(0x03)]
    public void A_cell_of_the_opcode_grid_is_inverted_with_all_its_text_under_the_pointer_and_pressed(int opcode)
    {
        var mods = CurrentApp.Mods;
        using var sheet = new OpcodeSheetViewModel(CurrentApp.Localizer, new KnownParts(mods.Parts, mods.Techs), mods.Parts, sandbox: true);
        sheet.Update(new CareerSummary(
            1, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(), ImmutableSortedSet.Create<string>(StringComparer.Ordinal)));
        sheet.Mode = OpcodeSheetMode.Grid;
        var view = new OpcodeSheetView { DataContext = sheet };
        var window = new Window { Width = 560, Height = 900, Content = view };
        window.Show();
        Render();
        try
        {
            var cell = view.GetVisualDescendants().OfType<Button>().First(button => button.DataContext is OpcodeCell found && found.Opcode == opcode);
            void Inverted()
            {
                Assert.NotEqual(Colors.Transparent, Behind(cell));
                Assert.All(cell.GetVisualDescendants().OfType<TextBlock>(), text => Assert.Equal(Of(PaletteRole.OnAccent), Of(text.Foreground)));
            }

            Hover(window, cell);
            Inverted();

            window.MouseDown(Centre(window, cell), MouseButton.Left);
            Render();
            Assert.Contains(":pressed", cell.Classes);
            Inverted();
        }
        finally
        {
            window.Close();
        }
    }
}
