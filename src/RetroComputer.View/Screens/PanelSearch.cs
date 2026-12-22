namespace RetroComputer.View.Screens;

/// <summary>A panel's view that has something to search: what Ctrl+F (Cmd+F on macOS) asks of the active panel.</summary>
public interface IPanelSearch
{
    /// <summary>Opens the panel's search, ready to type in; does nothing when the panel has none to show.</summary>
    void OpenSearch();
}
