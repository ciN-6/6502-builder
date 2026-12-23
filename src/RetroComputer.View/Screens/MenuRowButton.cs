using Avalonia.Controls;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.View.Screens;

/// <summary>A line of a page of the main menu: a button that takes the name of what it is, so that a test can find it.</summary>
public sealed class MenuRowButton : Button
{
    protected override Type StyleKeyOverride => typeof(Button);

    public MenuRowButton()
    {
        // The keys go to the menu, which moves the arrow; a button holding the focus would answer Enter on its own.
        Focusable = false;
        DataContextChanged += (_, _) => Name = DataContext is MenuRowViewModel row ? NameOf(row.Id) : null;
    }

    private static string NameOf(string id) => id switch
    {
        "continue" => "ContinueButton",
        "new-career" => "NewCareerButton",
        "careers" => "CareersButton",
        "options" => "OptionsButton",
        "quit" => "QuitButton",
        "open-folder" => "OpenSaveFolderButton",
        "back" => "BackButton",
        "palette" => "PaletteButton",
        "display" => "DisplayButton",
        _ => "CareerButton",
    };
}
