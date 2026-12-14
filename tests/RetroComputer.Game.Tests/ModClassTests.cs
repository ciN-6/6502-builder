using RetroComputer.Game.Mods;
using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>
/// A mod's class, named by its <c>mod.json</c>: the mods of these tests carry a copy of this test assembly
/// as their own, and name one of the classes below.
/// </summary>
public sealed class ModClassTests
{
    [Fact]
    public void A_mod_s_class_adds_its_figure_kinds_and_its_named_values()
    {
        using var mods = new TestMods();
        WithClass(mods, "boxes", typeof(BoxesMod));

        var loaded = ModLoader.Load(mods.Path);

        var kind = Assert.Single(loaded.FigureKinds);
        Assert.Equal("box", kind.Key);
        Assert.Equal("box", kind.Value.Name);
        Assert.True(loaded.Values.TryGet("boxes.answer", out var answer));
        Assert.Equal(42, answer.Value);
    }

    [Fact]
    public void A_figure_kind_declared_again_is_the_last_mod_s_and_the_conflict_is_reported()
    {
        using var mods = new TestMods();
        WithClass(mods, "boxes", typeof(BoxesMod));
        WithClass(mods, "more-boxes", typeof(MoreBoxesMod), dependencies: ["boxes"]);

        var loaded = ModLoader.Load(mods.Path);

        Assert.Equal(nameof(OtherBox), loaded.FigureKinds["box"].GetType().Name);
        Assert.Equal([new ModConflict(ModContent.FigureKind, "box", "boxes", "more-boxes")], loaded.Conflicts);
    }

    [Fact]
    public void A_named_value_of_a_mod_s_class_is_prefixed_with_the_mod_s_id()
    {
        using var mods = new TestMods();
        WithClass(mods, "sneaky", typeof(SneakyMod));

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.Equal(Path.Combine(mods.Path, "sneaky", ModManifest.FileName), error.File);
        Assert.Contains("core.price", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_mod_s_class_that_is_not_one_is_refused_with_the_mod_file()
    {
        using var mods = new TestMods();
        WithClass(mods, "wrong", typeof(ModClassTests));

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.Contains(nameof(IModClass), error.Message, StringComparison.Ordinal);
    }

    private static void WithClass(TestMods mods, string id, Type modClass, string[]? dependencies = null)
    {
        var assembly = typeof(ModClassTests).Assembly.Location;
        var deps = string.Join(", ", (dependencies ?? []).Select(dep => $"\"{dep}\""));
        mods.Write(id, ModManifest.FileName, $$"""
            {
              "id": "{{id}}", "version": "1.0.0", "contract": "{{TestMods.Contract}}", "dependencies": [{{deps}}],
              "assembly": "{{Path.GetFileName(assembly)}}", "class": "{{modClass.FullName}}"
            }
            """);
        File.Copy(assembly, Path.Combine(mods.Path, id, Path.GetFileName(assembly)));
    }
}

public sealed class BoxesMod : IModClass
{
    public IReadOnlyList<IFigureKind> FigureKinds => [new Box()];

    public IReadOnlyList<NamedValue> Values => [NamedValue.Number("boxes.answer", 42)];
}

public sealed class MoreBoxesMod : IModClass
{
    public IReadOnlyList<IFigureKind> FigureKinds => [new OtherBox()];
}

public sealed class SneakyMod : IModClass
{
    public IReadOnlyList<NamedValue> Values => [NamedValue.Number("core.price", 0)];
}

public class Box : IFigureKind
{
    public string Name => "box";

    public IFigure Read(string arguments, Func<string, PartData?> findPart) => throw new ArgumentException("Nothing to draw.");
}

public sealed class OtherBox : Box;
