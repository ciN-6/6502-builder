using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>The class of the core mod, named by its <c>mod.json</c>: the figure kinds its explanations draw, and its validations.</summary>
public sealed class CoreMod : IModClass
{
    public IReadOnlyList<IFigureKind> FigureKinds { get; } = [new PinoutFigureKind()];

    public IReadOnlyList<IValidation> Validations { get; } = [new NopValidation(), new BlinkValidation(), new RotationValidation(), new ScrollingMessageValidation(), new WholeMessageValidation(), new StackValidation(), new SubroutineValidation(), new RingingClockValidation(), new CleanClockValidation()];
}
