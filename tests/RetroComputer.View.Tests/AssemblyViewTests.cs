using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using RetroComputer.Game.Drawers;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Explanations;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The Editor's Assembly tab in the real window, with the core mod and the real logic thread, on the reference build of
/// <em>A ROM full of instructions</em> with its Blink record set, so that opening it unlocks <em>Assembly</em>: a source
/// typed, coloured, refused with its error underlined, then assembled, and the hex tab showing its bytes.
/// </summary>
public sealed class AssemblyViewTests : IDisposable
{
    private const string CareerId = "rom-full-of-instructions";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void A_source_typed_is_coloured_its_error_underlined_and_once_assembled_the_hex_tab_shows_its_bytes()
    {
        var data = new DataFolder(_folder);
        CopyReference(data);
        using var logic = CurrentApp.StartLogicThread(data);
        var window = CurrentApp.CreateMainWindow(logic, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();

        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);

        // Opening the career unlocks Assembly, which opens the Editor's Assembly tab, in front.
        Until(() => career.Editor.IsAssemblyOpen && career.Editor.ShowsAssembly, seconds: 10);
        career.Drawers.MovePanel(CorePanels.Editor, DrawerSide.Left);
        career.Drawers.OpenPanel(CorePanels.Editor);
        career.Drawers.Left.Resize(560);
        career.Instruction.Choose("core.assembly");
        career.Drawers.OpenPanel(CorePanels.Instruction);
        career.Drawers.Right.Resize(520);
        Render();
        var left = Find<DrawerView>(window, "LeftDrawer");
        Until(() => left.GetVisualDescendants().OfType<AssemblyView>().Any(view => view.IsEffectivelyVisible));
        var view = left.GetVisualDescendants().OfType<AssemblyView>().Single();
        var source = Find<AvaloniaEdit.TextEditor>(view, "Source");

        // Typed: the first line in column 1, which reads as a label.
        Click(window, source);
        foreach (var line in (string[])["  .org $8000", "lda #$ff", "sta $6002"])
        {
            window.KeyTextInput(line);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        }
        // An R typed in the source turns nothing on the workbench, even with a part selected.
        var selected = career.Workbench.Layout.Parts.Last(part => part.Part.Data.Holes.Count == 0 && !part.Part.Part.IsInSocket);
        career.Workbench.Select(selected.Bounds.Centre);
        Assert.NotNull(career.Workbench.Selected);
        Click(window, source);
        window.KeyPress(Key.R, RawInputModifiers.None, PhysicalKey.R, "r");
        window.KeyTextInput("r");
        window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
        for (var frame = 0; frame < 10; frame++)
            Render();
        Assert.Equal(selected.Orientation, career.Workbench.Layout.Part(selected.Part.Part.Id)!.Orientation);
        Render();
        var assembly = career.Editor.Assembly!;
        Assert.StartsWith("  .org $8000\n", assembly.Source.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains(view.Colorizer.Segments, segment => segment is { Line: 1, Kind: SegmentKind.Directive });

        // The auto-indent keeps the first line's spaces: take them off the second line to make the error.
        var text = assembly.Source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        source.Text = string.Join("\n", text[0], text[1].TrimStart(), "  sta $6002", "");
        Render();
        Click(window, Find<Button>(view, "AssembleButton"));
        Until(() => assembly.Errors.Count == 1);
        Render();
        var error = Assert.Single(assembly.Errors);
        Assert.Equal((2, 1, 3), (error.Line, error.Column, error.Length));
        Assert.Equal([(2, 1, 3)], view.Colorizer.Errors);
        Assert.Equal("Line 2, column 1: lda is in column 1, where it reads as a label: indent the instruction.",
            Find<ItemsControl>(view, "ErrorList").GetVisualDescendants().OfType<SelectableTextBlock>().Single().Text);
        Until(() => !career.Announcement.IsShown && !career.Refusal.IsShown, seconds: 10);
        Render();
        Screenshots.Save(window, "assembly-error.png");

        // Indented and assembled: no error, and up to date.
        source.Text = Blink;
        Render();
        Until(() => assembly.IsOutOfDate);
        Render();
        Assert.True(Find<Border>(view, "OutOfDate").IsEffectivelyVisible);
        Click(window, Find<Button>(view, "AssembleButton"));
        Until(() => assembly.IsAssembled && !assembly.IsOutOfDate);
        Render();
        Assert.Empty(assembly.Errors);
        Assert.False(Find<Border>(view, "OutOfDate").IsEffectivelyVisible);
        Assert.Contains(view.Colorizer.Segments, segment => segment is { Kind: SegmentKind.Label });

        // The Tech panel's asm blocks take the same colours.
        var explanation = Find<DrawerView>(window, "RightDrawer").GetVisualDescendants().OfType<ExplanationView>().First();
        var coloured = explanation.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>()
            .Select(editor => editor.TextArea.TextView.LineTransformers.OfType<SourceColorizer>().SingleOrDefault())
            .OfType<SourceColorizer>().ToList();
        Assert.NotEmpty(coloured);
        Assert.All(coloured, colorizer => Assert.DoesNotContain(colorizer.Segments, segment => segment.Kind == SegmentKind.Error));
        Screenshots.Save(window, "assembly.png");

        // The hex tab shows the bytes.
        var editorView = left.GetVisualDescendants().OfType<EditorView>().Single();
        Click(window, Find<ToggleButton>(editorView, "HexTab"));
        Render();
        Assert.True(career.Editor.ShowsHex);
        Until(() => career.Editor.VisibleRows.Count > 0 && career.Editor.VisibleRows[0].Hex == "A9 FF 8D 02 60 A9 55 8D");
        career.Editor.GoToText = "$7FFC";
        career.Editor.GoToCommand.Execute(null);
        Render();
        Assert.Equal("00 00 00 00 00 80 00 00", career.Editor.VisibleRows.Single(row => row.ChipAddress == "7FF8").Hex);
        Screenshots.Save(window, "assembly-hex.png");
        window.Close();
    }

    private const string Blink = """
          .org $8000

        reset:
          lda #$ff
          sta $6002

        loop:
          lda #$55
          sta $6000
          lda #$aa
          sta $6000
          jmp loop

          .org $fffc
          .word reset
          .word $0000
        """;

    /// <summary>The reference build of <em>A ROM full of instructions</em>, its Blink record set before Assembly unlocked.</summary>
    internal static void CopyReference(DataFolder data)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        var career = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "career.json")))!.AsObject();
        career["records"] = new JsonObject
        {
            ["core.rom-full-of-instructions"] = new JsonObject
            {
                ["met"] = new JsonObject { ["core.blink"] = new JsonArray("work-units-per-second") },
                ["values"] = new JsonObject { ["core.blink"] = new JsonObject { ["work-units-per-second"] = 1.33 } },
            },
        };
        File.WriteAllText(data.CareerFile(CareerId), career.ToJsonString());
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile(CareerId, "main"));
    }
}
