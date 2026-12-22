using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Panels;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The Calculator on screen: the three bases follow each other as the player types, the result shows its flags.</summary>
public sealed class CalculatorViewTests : IDisposable
{
    private readonly CalculatorViewModel _calculator = new();
    private readonly Window _window;
    private readonly CalculatorView _view;

    public CalculatorViewTests()
    {
        _view = new CalculatorView { DataContext = _calculator };
        _window = new Window { Width = 520, Height = 520, Content = _view };
        _window.Show();
        Render();
    }

    public void Dispose() => _window.Close();

    private string Text(string name) => Find<TextBox>(_view, name).Text ?? "";

    private void Type(string name, string text)
    {
        Find<TextBox>(_view, name).Text = text;
        Render();
    }

    [AvaloniaFact]
    public void Typing_in_hex_shows_the_value_in_binary_and_decimal_too()
    {
        Type("AHex", "$FE");

        Assert.Equal("11111110", Text("ABinary"));
        Assert.Equal("254", Text("ADecimal"));
        Assert.Equal("$FE", Text("AHex"));
    }

    [AvaloniaFact]
    public void A_text_that_is_no_value_is_flagged_and_the_other_bases_are_left_alone()
    {
        Type("AHex", "$42");

        Type("ABinary", "12");

        Assert.Contains("invalid", Find<TextBox>(_view, "ABinary").Classes);
        Assert.Equal("$42", Text("AHex"));
        Assert.Equal("66", Text("ADecimal"));
    }

    [AvaloniaFact]
    public void The_result_and_the_flags_show_for_7F_plus_01()
    {
        Type("AHex", "$7F");
        Type("BHex", "$01");

        Assert.Equal("$80", Text("ResultHex"));
        Assert.Equal("10000000", Text("ResultBinary"));
        Assert.Equal("128", Text("ResultDecimal"));
        Assert.Contains("set", Find<TextBlock>(_view, "NegativeFlag").Classes);
        Assert.Contains("set", Find<TextBlock>(_view, "OverflowFlag").Classes);
        Assert.DoesNotContain("set", Find<TextBlock>(_view, "CarryFlag").Classes);
        Assert.DoesNotContain("set", Find<TextBlock>(_view, "ZeroFlag").Classes);
    }

    [AvaloniaFact]
    public void Choosing_16_bits_and_the_signed_reading_changes_what_is_shown()
    {
        Type("AHex", "$FE");
        _calculator.IsSigned = true;
        Render();
        Assert.Equal("-2", Text("ADecimal"));

        Find<RadioButton>(_view, "Bits16").IsChecked = true;
        Render();
        Assert.Equal("$00FE", Text("AHex"));
        Assert.Equal("254", Text("ADecimal"));
    }

    [AvaloniaFact]
    public void Choosing_an_operation_in_the_list_recomputes_the_result()
    {
        Type("AHex", "$0F");
        Type("BHex", "$F0");

        Find<ListBox>(_view, "OperationList").SelectedItem = _calculator.Operations.Single(item => item.Operation == CalculatorOperation.Or);
        Render();

        Assert.Equal("$FF", Text("ResultHex"));
    }

    [AvaloniaFact]
    public void The_panel_opens_in_the_right_drawer_of_a_new_career_with_its_view()
    {
        var career = new RetroComputer.Presentation.Screens.CareerViewModel(CurrentApp.Localizer, () => { });
        var window = new Window { Width = 1200, Height = 800, Content = new CareerView { DataContext = career } };
        window.Show();
        Render();

        Assert.Contains(career.Drawers.Right.Tabs, tab => tab.Id == CorePanels.Calculator);
        Assert.Same(career.Calculator, career.Drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.Calculator).Content);
        window.Close();
    }
}
