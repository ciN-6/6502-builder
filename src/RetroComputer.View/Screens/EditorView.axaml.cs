using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.View.Screens;

/// <summary>
/// The Editor in hex. Its code-behind ties the scroll bar to the rows on screen, and lets Enter in a box do what its button
/// does.
/// </summary>
public sealed partial class EditorView : UserControl, IPanelSearch
{
    private EditorViewModel? _editor;
    private bool _following;

    public EditorView()
    {
        InitializeComponent();
        Scroll.Scroll += (_, e) =>
        {
            if (!_following)
                _editor?.ScrollTo((int)Math.Round(e.NewValue));
        };
        FillBox.KeyDown += (_, e) => OnEnter(e, _editor?.FillCommand);
        GoToBox.KeyDown += (_, e) =>
        {
            OnEnter(e, _editor?.GoToCommand);
            if (e.Handled)
                Hex.Focus();
        };
    }

    /// <summary>The search of the Assembly's source, while the Assembly tab is in front; the hex tab has none.</summary>
    public void OpenSearch()
    {
        if (_editor is { ShowsAssembly: true, IsAssemblyOpen: true })
            AssemblyPanel.OpenSearch();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_editor is not null)
            _editor.PropertyChanged -= OnEditorChanged;
        _editor = DataContext as EditorViewModel;
        if (_editor is not null)
            _editor.PropertyChanged += OnEditorChanged;
        FollowEditor();
    }

    private void OnEditorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(EditorViewModel.TopRow) or nameof(EditorViewModel.VisibleRowCount))
            FollowEditor();
    }

    private void FollowEditor()
    {
        if (_editor is null) return;
        _following = true;
        Scroll.Maximum = EditorViewModel.RowCount - _editor.VisibleRowCount;
        Scroll.ViewportSize = _editor.VisibleRowCount;
        Scroll.LargeChange = _editor.VisibleRowCount;
        Scroll.Value = _editor.TopRow;
        _following = false;
    }

    private static void OnEnter(KeyEventArgs e, System.Windows.Input.ICommand? command)
    {
        if (e.Key != Key.Enter || command is null || !command.CanExecute(null)) return;
        command.Execute(null);
        e.Handled = true;
    }
}
