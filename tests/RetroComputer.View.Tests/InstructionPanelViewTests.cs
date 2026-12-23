using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Explanations;
using RetroComputer.View.Screens;
using RetroComputer.View.Workbenches;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The Instruction panel's explanation turned into controls, in the real window, against the real logic thread and
/// the core mod; a test mod loaded after it replaces the explanation of <i>The bare processor</i> with a
/// document holding every kind of block.
/// </summary>
public sealed class InstructionPanelViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s";

    private const string Code = "reset:\n  lda #$42\n  sta $6000";

    private const string Document = $"""
        # Every block

        A paragraph with *italic*, **bold**, `inline code`, the [W65C02S](part:core.w65c02s) and its pin
        [RESB](pin:core.w65c02s/40), which resets it.

        ## A section

        - A bullet
        - Another bullet

        3. Third
        4. Fourth

        | Pin | Name |
        |---|---:|
        | 40 | [RESB](pin:core.w65c02s/40) |

        ```asm
        {Code}
        ```

        ```pinout core.w65c02s highlight=40
        ```
        """;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly SteppedLogic _logic = new SteppedLogic();
    private readonly MainWindow _window;

    public InstructionPanelViewTests()
    {
        var test = Path.Combine(_folder, "test");
        Directory.CreateDirectory(Path.Combine(test, "lang", "en", "techs"));
        File.WriteAllText(Path.Combine(test, "lang", "en", "techs", "core.hard-wired-nop.md"), Document);
        var manifest = new ModManifest("test", new Version(1, 0, 0), ContractVersion.Current, ["core"], null, test);
        var explanations = TechExplanations.Load(CurrentApp.Mods with { Mods = [.. CurrentApp.Mods.Mods, manifest] }, CurrentApp.Localizer);
        Assert.Empty(explanations.Errors);

        var shell = new ShellViewModel(CurrentApp.Localizer, quit: () => { }, _logic, CurrentApp.Mods.Parts, explanations: explanations, datasheets: PartDatasheets.Load(CurrentApp.Mods, CurrentApp.Localizer), techs: CurrentApp.Mods.Techs);
        _window = new MainWindow { DataContext = shell };
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1)
            && !_window.GetVisualDescendants().OfType<MainMenuView>().Any()
            && Explanation.Blocks.Count > 0);
        Buy(Career, Cpu);
        Render();
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);

    private ExplanationView Explanation => Find<ExplanationView>(_window, "Explanation");

    // The explanation is foldable: the blocks of "A section" sit, closed or open, in the body that follows its header, at index 3.
    private T Block<T>(int index) where T : Control =>
        Assert.IsType<T>(index < 3 ? Explanation.Blocks[index] : ((Panel)Explanation.Blocks[3]).Children[index - 3]);

    [AvaloniaFact]
    public void The_explanation_is_foldable_with_the_first_Section_open_and_a_click_on_its_header_closes_it_in_the_view_model()
    {
        Assert.True(Explanation.AreSectionsFoldable);
        Assert.False(Find<ExplanationView>(_window, "Hints").AreSectionsFoldable);
        Assert.Equal([0], Career.Instruction.OpenSections);
        var body = Explanation.GetVisualDescendants().OfType<Control>().Single(c => c.Classes.Contains("section-body"));
        Assert.True(body.IsVisible);

        Click(_window, Explanation.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("section-toggle")));
        Assert.Empty(Career.Instruction.OpenSections);
        Assert.False(body.IsVisible);

        // The view model drives the view back, as when the player returns to a tech.
        Career.Instruction.SetSectionOpen(0, true);
        Render();
        Assert.True(Explanation.GetVisualDescendants().OfType<Control>().Single(c => c.Classes.Contains("section-body")).IsVisible);
    }

    [AvaloniaFact]
    public void The_Instruction_panel_is_open_in_the_right_drawer_on_the_first_tech_unlocked()
    {
        Assert.Equal("core.hard-wired-nop", Career.Instruction.TechId);
        var right = Find<DrawerView>(_window, "RightDrawer");
        Assert.True(right.GetVisualDescendants().OfType<InstructionPanelView>().Single().IsEffectivelyVisible);
        Assert.False(Find<TextBlock>(_window, "NoExplanation").IsVisible);
    }

    [AvaloniaFact]
    public void Each_block_of_the_document_becomes_its_own_control()
    {
        Assert.Equal(
            ["heading1", "paragraph", "section-toggle", "section-body"],
            Explanation.Blocks.Select(block => block.Classes.Single()));
        Assert.Equal(
            ["list", "list", "table", "code", "figure"],
            ((Panel)Explanation.Blocks[3]).Children.Select(block => block.Classes.Single()));

        // Text: selectable, wrapping, references kept where they are.
        var paragraph = Block<ExplanationTextBlock>(1);
        Assert.IsAssignableFrom<SelectableTextBlock>(paragraph);
        Assert.Equal(TextWrapping.Wrap, paragraph.TextWrapping);
        Assert.Equal("A paragraph with italic, bold, inline code, the W65C02S and its pin RESB, which resets it.", paragraph.PlainText);
        Assert.Equal(
            [new ReferenceTarget(Cpu), new ReferenceTarget(Cpu, 40)],
            paragraph.References.Select(reference => reference.Target));
        Assert.Equal("Every block", Block<ExplanationTextBlock>(0).PlainText);
        Assert.Equal(16, Block<ExplanationTextBlock>(0).FontSize);
        Assert.Equal(16, Explanation.Blocks[2].GetVisualDescendants().OfType<ExplanationTextBlock>().Single().FontSize);

        // Lists: a marker beside each item.
        var bullets = Block<Grid>(3);
        Assert.Equal(["•", "•"], bullets.Children.OfType<TextBlock>().Where(text => text.Classes.Contains("marker")).Select(text => text.Text));
        var numbers = Block<Grid>(4);
        Assert.Equal(["3.", "4."], numbers.Children.OfType<TextBlock>().Where(text => text.Classes.Contains("marker")).Select(text => text.Text));
        Assert.Equal(
            ["A bullet", "Another bullet"],
            bullets.GetVisualDescendants().OfType<ExplanationTextBlock>().Select(text => text.PlainText));

        // A table: a cell per cell, the header first, columns aligned as written.
        var table = Block<Grid>(5);
        Assert.Equal(2, table.RowDefinitions.Count);
        Assert.Equal(2, table.ColumnDefinitions.Count);
        var cells = table.GetVisualDescendants().OfType<ExplanationTextBlock>().ToList();
        Assert.Equal(["Pin", "Name", "40", "RESB"], cells.Select(cell => cell.PlainText));
        Assert.Equal(FontWeight.SemiBold, cells[0].FontWeight);
        Assert.Equal(Avalonia.Media.TextAlignment.Right, cells[3].TextAlignment);
        Assert.Equal(new ReferenceTarget(Cpu, 40), Assert.Single(cells[3].References).Target);

        // Code: a read-only editor and a button that copies it.
        var code = Block<Border>(6);
        var editor = code.GetVisualDescendants().OfType<TextEditor>().Single();
        Assert.True(editor.IsReadOnly);
        Assert.Equal(Code, editor.Text);
        Assert.Equal("Copy", code.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("copy")).Content);

        // A figure: drawn by code, as large as it is.
        var figure = Block<FigureControl>(7);
        Assert.Equal(figure.Figure.Bounds.Height * figure.Scale, figure.Bounds.Height, 3);
        Assert.True(figure.Bounds.Height > 100);
    }

    [AvaloniaFact]
    public void Copy_puts_the_code_on_the_clipboard()
    {
        var copy = Block<Border>(6).GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("copy"));

        Click(_window, copy);

        var clipboard = _window.Clipboard!;
        var text = clipboard.TryGetTextAsync();
        Until(() => text.IsCompleted);
        Assert.Equal(Code, text.Result);
    }

    [AvaloniaFact]
    public void Hovering_RESB_highlights_pin_40_of_the_placed_CPU_and_hovering_the_part_its_inventory_line()
    {
        var paragraph = Block<ExplanationTextBlock>(1);

        // The part, still in the Inventory.
        _window.MouseMove(OnScreen(paragraph, "W65C02S"));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new ReferenceTarget(Cpu), Career.Instruction.Hovered);
        Assert.Contains("highlighted", InventoryLine(Cpu).Classes);

        // Placed on the workbench, then its pin.
        Career.Workbench.DropPart(Cpu, new PaintPoint(1500, 1200));
        Until(() => Career.Workbench.Layout.Parts.Any(part => part.Part.Part.PartId == Cpu));
        var cpu = Career.Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == Cpu);
        Assert.Equal("core.hard-wired-nop", Career.Instruction.TechId);
        Render();
        paragraph = Block<ExplanationTextBlock>(1);

        _window.MouseMove(OnScreen(paragraph, "RESB"));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new ReferenceTarget(Cpu, 40), Career.Instruction.Hovered);
        Assert.Equal(new ReferenceTarget(Cpu, 40), Career.Workbench.Highlighted);
        Assert.Equal([cpu.Pins[39]], Find<EffectsLayer>(_window, "Effects").Highlights.Pins);
        Render();
        Screenshots.Save(_window, "tech-panel-resb-hovered.png");

        // Off the reference, the highlight goes.
        _window.MouseMove(OnScreen(paragraph, "paragraph"));
        Dispatcher.UIThread.RunJobs();
        Assert.Null(Career.Instruction.Hovered);
        Assert.Empty(Find<EffectsLayer>(_window, "Effects").Highlights.Pins);
    }

    [AvaloniaFact]
    public void The_context_menu_of_a_reference_opens_the_Datasheet_of_its_part_and_elsewhere_in_the_text_has_no_Datasheet()
    {
        var paragraph = Block<ExplanationTextBlock>(1);
        Assert.NotEqual(CorePanels.Datasheet, Career.Drawers.Right.ActiveTab?.Id);

        // Off a reference: the text's own menu, with no Datasheet in it.
        var elsewhere = OnScreen(paragraph, "paragraph");
        _window.MouseDown(elsewhere, MouseButton.Right);
        _window.MouseUp(elsewhere, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotContain(paragraph.ContextMenu?.Items.OfType<MenuItem>() ?? [], item => item.Classes.Contains("datasheet"));
        Assert.Null(Career.Datasheet.PartId);
        paragraph.ContextFlyout?.Hide();
        paragraph.ContextMenu?.Close();
        Dispatcher.UIThread.RunJobs();

        // On the reference to the part: "Datasheet", in the player's language.
        var onPart = OnScreen(paragraph, "W65C02S");
        _window.MouseDown(onPart, MouseButton.Right);
        _window.MouseUp(onPart, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        var item = Assert.Single(paragraph.ContextMenu!.Items.OfType<MenuItem>());
        Assert.Equal("Datasheet", item.Header);
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(Cpu, Career.Datasheet.PartId);
        Assert.True(Career.Drawers.Right.IsOpen);
        Assert.Equal(CorePanels.Datasheet, Career.Drawers.Right.ActiveTab?.Id);
    }

    /// <summary>The middle of the first letter after the start of <paramref name="word"/> in a block of text, in the window.</summary>
    private Point OnScreen(ExplanationTextBlock text, string word)
    {
        var index = text.PlainText.IndexOf(word, StringComparison.Ordinal) + 1;
        var box = text.TextLayout.HitTestTextPosition(index);
        var inBlock = new Point(box.X + text.Padding.Left + 1, box.Y + box.Height / 2 + text.Padding.Top);
        return text.TranslatePoint(inBlock, _window)!.Value;
    }

    private Border InventoryLine(string partId) =>
        _window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("inventory-item") && border.DataContext is InventoryItemViewModel item && item.PartId == partId);
}
