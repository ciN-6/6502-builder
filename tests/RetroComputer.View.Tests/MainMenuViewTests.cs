using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using RetroComputer.Game.Persistence;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The main menu's button that opens the save folder, with the opening itself replaced by the test.</summary>
public sealed class MainMenuViewTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void Clicking_Open_save_folder_opens_the_saves_folder()
    {
        var data = new DataFolder(_folder);
        var opened = new List<string>();
        var window = CurrentApp.CreateMainWindow(data: data, openFolder: opened.Add);
        window.Show();
        Render();
        var button = Find<Button>(window, "OpenSaveFolderButton");
        Assert.True(button.IsVisible);
        Assert.Equal("Open save folder", button.Content);

        Click(window, button);

        Assert.Equal([Path.GetFullPath(data.SavesFolder)], opened);
        window.Close();
    }

    [AvaloniaFact]
    public void Without_a_data_folder_Open_save_folder_is_hidden()
    {
        var window = OpenMainWindow();

        Assert.False(Find<Button>(window, "OpenSaveFolderButton").IsVisible);
        window.Close();
    }
}
