using System.ComponentModel;
using Avalonia.Controls;
using AvaloniaEdit.Search;
using RetroComputer.Presentation.Panels;
using RetroComputer.View.Look;

namespace RetroComputer.View.Screens;

/// <summary>
/// The Editor's Assembly tab. AvaloniaEdit's text is no bindable property, so its code-behind keeps the editor's document
/// and the view model's source in step, and hands the segments and the errors to the <see cref="SourceColorizer"/>.
/// </summary>
public sealed partial class AssemblyView : UserControl, IPanelSearch
{
    private readonly SourceColorizer _colorizer = new();
    private AssemblyViewModel? _assembly;
    private readonly SearchPanel _search;
    private bool _following;

    public AssemblyView()
    {
        InitializeComponent();
        Roles.RedrawOnChange(Source);
        Source.TextArea.TextView.LineTransformers.Add(_colorizer);
        _search = SearchPanel.Install(Source);
        Source.TextChanged += (_, _) =>
        {
            if (!_following && _assembly is not null)
                _assembly.Source = Source.Text;
        };
    }

    /// <summary>Opens the search AvaloniaEdit provides, with its replace toggle, on the source. Its texts are AvaloniaEdit's: English (or Chinese).</summary>
    public void OpenSearch() => _search.Open();

    /// <summary>The search AvaloniaEdit provides on the source, which the tests read.</summary>
    public SearchPanel Search => _search;

    /// <summary>The colorizer of the source, which the tests read.</summary>
    public SourceColorizer Colorizer => _colorizer;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_assembly is not null)
            _assembly.PropertyChanged -= OnAssemblyChanged;
        _assembly = DataContext as AssemblyViewModel;
        if (_assembly is not null)
            _assembly.PropertyChanged += OnAssemblyChanged;
        FollowSource();
        FollowHighlighting();
    }

    private void OnAssemblyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AssemblyViewModel.Source):
                FollowSource();
                break;
            case nameof(AssemblyViewModel.Segments) or nameof(AssemblyViewModel.Errors):
                FollowHighlighting();
                break;
        }
    }

    /// <summary>The editor shows the view model's source, unless it already does, as while the player types.</summary>
    private void FollowSource()
    {
        var text = _assembly?.Source ?? "";
        if (Source.Text == text)
            return;
        _following = true;
        Source.Text = text;
        _following = false;
    }

    private void FollowHighlighting()
    {
        _colorizer.Segments = _assembly?.Segments ?? [];
        _colorizer.Errors = [.. (_assembly?.Errors ?? []).Select(error => (error.Line, error.Column, error.Length))];
        Source.TextArea.TextView.Redraw();
    }
}
