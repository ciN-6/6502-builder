namespace RetroComputer.Modding.Tests;

public sealed class FigureKindTests
{
    [Fact]
    public void A_mod_class_adds_nothing_by_default()
    {
        IModClass modClass = new Nothing();

        Assert.Empty(modClass.FigureKinds);
        Assert.Empty(modClass.Values);
    }

    [Fact]
    public void A_figure_kind_reads_its_arguments_against_the_parts_loaded()
    {
        IFigureKind kind = new Box();
        var part = new PartData("mod.thing", "mod.part.thing", [new PinData(1, "OUT", PinKind.PushPull)], new ModulePackage(1), new Money(100));

        var figure = kind.Read("mod.thing", id => id == part.Id ? part : null);

        Assert.Equal(new PaintRectangle(0, 0, 100, 100), figure.Bounds);
        Assert.Throws<ArgumentException>(() => kind.Read("mod.other", _ => null));
    }

    private sealed class Nothing : IModClass;

    private sealed class Box : IFigureKind
    {
        public string Name => "box";

        public IFigure Read(string arguments, Func<string, PartData?> findPart) =>
            findPart(arguments) is null ? throw new ArgumentException($"No part {arguments}.", nameof(arguments)) : new BoxFigure();
    }

    private sealed class BoxFigure : IFigure
    {
        public PaintRectangle Bounds => new(0, 0, 100, 100);

        public void Draw(IPainter painter) => painter.Rectangle(Bounds, new PaintColor(0, 0, 0));
    }
}
