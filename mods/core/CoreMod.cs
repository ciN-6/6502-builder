using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>The class of the core mod, named by its <c>mod.json</c>: the figure kinds its explanations draw.</summary>
public sealed class CoreMod : IModClass
{
    public IReadOnlyList<IFigureKind> FigureKinds { get; } = [new PinoutFigureKind()];
}
