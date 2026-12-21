using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The Editor in hex in the real window, with the core mod and the real logic thread: a saved career whose NOP record is
/// set but which has not yet unlocked <em>A ROM full of instructions</em>, so that opening it unlocks the tech.
/// </summary>
public sealed class EditorViewTests : IDisposable
{
    private const string CareerId = "editor";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void The_Editor_appears_on_the_unlock_and_filling_with_EA_then_typing_00_80_at_7FFC_sends_the_commands()
    {
        var data = new DataFolder(_folder);
        SaveCareer(data);
        using var logic = CurrentApp.StartLogicThread(data);
        var channels = new RecordingChannels(logic);
        var window = CurrentApp.CreateMainWindow(channels, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();

        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);

        // Opening the career unlocks the tech, which opens the Editor in the right drawer.
        var right = Find<DrawerView>(window, "RightDrawer");
        Until(() => career.Drawers.Right.Tabs.Any(tab => tab.Id == CorePanels.Editor));
        Render();
        var tab = right.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("tab") && border.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == "Editor"));
        Click(window, tab);
        Until(() => right.GetVisualDescendants().OfType<EditorView>().Any());
        Render();
        var editor = right.GetVisualDescendants().OfType<EditorView>().Single();
        var hex = Find<HexView>(editor, "Hex");
        Until(() => career.Editor.VisibleRows.Count > 0 && career.Editor.VisibleRows[0].Hex.StartsWith("FF", StringComparison.Ordinal));

        // Only the rows on screen are made: as many as its height holds, out of 4096.
        Assert.InRange(career.Editor.VisibleRowCount, 10, 80);
        Assert.Equal(career.Editor.VisibleRowCount, career.Editor.VisibleRows.Count);
        Assert.InRange(career.Editor.VisibleRowCount * hex.RowHeight, hex.Bounds.Height - 3 * hex.RowHeight, hex.Bounds.Height);

        // Fill with $EA.
        Find<TextBox>(editor, "FillBox").Text = "$EA";
        Click(window, Find<Button>(editor, "FillButton"));

        // Go to $7FFC, typed in its box and confirmed with Enter, which hands the keys to the hex view; then 00 80.
        Click(window, Find<TextBox>(editor, "GoToBox"));
        window.KeyTextInput("$7FFC");
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Render();
        Assert.True(hex.IsFocused);
        Assert.Equal(0x7FFC, career.Editor.Cursor);
        window.KeyTextInput("00 80");
        Render();

        Assert.Equal(
            ["fill EA", "write 7FFC 00", "write 7FFD 80"],
            channels.Sent.Select(command => command switch
            {
                FillEditorImage fill => $"fill {fill.Value:X2}",
                WriteEditorBytes write => $"write {write.Offset:X4} {Convert.ToHexString(write.Bytes.AsSpan())}",
                _ => null,
            }).OfType<string>());
        Assert.Equal(0x7FFE, career.Editor.Cursor);

        // The logic thread has them: the summary's image says so.
        Until(() => channels.LastSnapshot?.Career.Editor is { Length: > 0 } image && image[0x7FFC] == 0x00 && image[0x7FFD] == 0x80 && image[0] == 0xEA);
        var row = career.Editor.VisibleRows.Single(visible => visible.ChipAddress == "7FF8");
        Assert.Equal(("FFF8", "EA EA EA EA 00 80 EA EA"), (row.CpuAddress, row.Hex));

        // Undo with the keyboard takes back the last byte.
        window.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, null);
        Render();
        Assert.Equal(0xEA, career.Editor.Image[0x7FFD]);
        window.KeyPress(Key.Y, RawInputModifiers.Control, PhysicalKey.Y, null);
        Render();
        Assert.Equal(0x80, career.Editor.Image[0x7FFD]);
        window.KeyPress(Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null);
        window.KeyTextInput("8");
        Render();

        Until(() => !career.Announcement.IsShown && !career.Refusal.IsShown, seconds: 10);
        Render();
        Screenshots.Save(window, "editor.png");
        window.Close();
    }

    /// <summary>A career whose NOP record is set, as <em>Bus monitor</em> leaves it, before the tech it unlocks has unlocked.</summary>
    private static void SaveCareer(DataFolder data)
    {
        var careerFile = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["mode"] = "career",
            ["savedAt"] = "2026-12-15T00:00:00+00:00",
            ["money"] = 8000,
            ["inventory"] = new JsonObject { ["core.wire"] = 20 },
            ["unlockedTechs"] = new JsonArray("core.bus-monitor", "core.clock", "core.reset", "core.the-bare-processor"),
            ["equipmentGrades"] = new JsonObject { ["core.clock-module"] = "slow" },
            ["records"] = new JsonObject
            {
                ["core.bus-monitor"] = new JsonObject
                {
                    ["met"] = new JsonObject { ["core.nop"] = new JsonArray("work-units-per-second") },
                    ["values"] = new JsonObject { ["core.nop"] = new JsonObject { ["work-units-per-second"] = 2.5 } },
                },
            },
            ["partsPlaced"] = new JsonObject(),
            ["workbenches"] = new JsonArray("main"),
        };
        var workbench = new JsonObject { ["schemaVersion"] = 1, ["parts"] = new JsonArray(), ["wires"] = new JsonArray(), ["controls"] = new JsonArray() };
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.WriteAllText(data.CareerFile(CareerId), careerFile.ToJsonString());
        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), workbench.ToJsonString());
    }

    /// <summary>The logic thread's channels, every command sent through them recorded, and the last snapshot taken kept.</summary>
    private sealed class RecordingChannels(ILogicChannels channels) : ILogicChannels
    {
        public List<Command> Sent { get; } = [];

        public Snapshot? LastSnapshot { get; private set; }

        public void Send(Command command)
        {
            lock (Sent)
                Sent.Add(command);
            channels.Send(command);
        }

        public void RequestSnapshot() => channels.RequestSnapshot();

        public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
        {
            if (!channels.TryTakeSnapshot(out snapshot))
                return false;
            LastSnapshot = snapshot;
            return true;
        }

        public bool TryTakeEvent([NotNullWhen(true)] out GameEvent? gameEvent) => channels.TryTakeEvent(out gameEvent);
    }
}
