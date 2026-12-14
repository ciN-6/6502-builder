namespace RetroComputer.Modding.Tests;

public sealed class NamedValueTests
{
    [Fact]
    public void A_named_value_carries_its_kind_and_what_it_is_shown_from()
    {
        Assert.Equal(
            new NamedValue("core.clock.frequency", NamedValueKind.Quantity, "Hz", 500, 0, default),
            NamedValue.Quantity("core.clock.frequency", 500, "Hz", decimals: 0));
        Assert.Equal(NamedValueKind.Money, NamedValue.Money("core.w65c02s.price", new Money(800)).Kind);
        Assert.Equal(new Money(800), NamedValue.Money("core.w65c02s.price", new Money(800)).Amount);
        Assert.Equal("core.part.w65c02s", NamedValue.Key("core.w65c02s.name", "core.part.w65c02s").Text);
        Assert.Equal("W65C02S", NamedValue.Raw("core.w65c02s.marking", "W65C02S").Text);
        Assert.Equal(60, NamedValue.Number("core.the-bare-processor.batch.core.wire", 60).Value);
    }

    [Theory]
    [InlineData("price")]
    [InlineData(".price")]
    [InlineData("core.")]
    [InlineData("core.a price")]
    [InlineData("core.a{b}")]
    [InlineData("core.a,b")]
    public void A_value_s_name_is_a_mod_s_id_a_dot_and_a_name_with_no_space_brace_or_comma(string name)
    {
        Assert.Throws<ArgumentException>(() => NamedValue.Number(name, 1));
    }

    [Fact]
    public void The_registry_finds_a_value_by_name_and_lists_them_in_name_order()
    {
        var values = new NamedValues();
        values.Set(NamedValue.Number("mod.b", 2));
        values.Set(NamedValue.Number("mod.a", 1));

        Assert.True(values.TryGet("mod.a", out var a));
        Assert.Equal(1, a.Value);
        Assert.False(values.TryGet("mod.c", out _));
        Assert.Equal(["mod.a", "mod.b"], values.All.Select(value => value.Name));
    }

    [Fact]
    public void Setting_a_value_again_replaces_it_and_says_so_only_when_it_changes()
    {
        var values = new NamedValues();
        var changed = new List<string>();
        values.Changed += (_, e) => changed.Add(e.Name);

        values.Set(NamedValue.Number("mod.speed", 1));
        values.Set(NamedValue.Number("mod.speed", 1));
        values.Set(NamedValue.Number("mod.speed", 2));

        Assert.True(values.TryGet("mod.speed", out var speed));
        Assert.Equal(2, speed.Value);
        Assert.Equal(["mod.speed", "mod.speed"], changed);
    }
}
