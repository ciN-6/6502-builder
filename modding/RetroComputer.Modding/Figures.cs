namespace RetroComputer.Modding;

/// <summary>
/// A kind of figure an explanation draws: a fenced code block whose info string starts with
/// <see cref="Name"/>, such as <c>```pinout core.w65c02s highlight=40</c>, is drawn by the game rather than
/// shown as code. The file stays valid CommonMark and reads as a code block elsewhere.
/// </summary>
/// <remarks>A mod declares its kinds through its <see cref="IModClass"/>; <c>core</c> declares <c>pinout</c>.</remarks>
public interface IFigureKind
{
    /// <summary>The first word of the info string, with no space: <c>pinout</c>.</summary>
    string Name { get; }

    /// <summary>
    /// Reads the rest of the info string into a figure, when the explanation is read: never during the
    /// simulation.
    /// </summary>
    /// <param name="arguments">The info string after the kind's name, trimmed: <c>core.w65c02s highlight=40</c>.</param>
    /// <param name="findPart">The data of a loaded part by its id, or <see langword="null"/> for an unknown one.</param>
    /// <exception cref="ArgumentException">The arguments are invalid, or name a part or a pin that does not exist; its message says which.</exception>
    IFigure Read(string arguments, Func<string, PartData?> findPart);
}

/// <summary>A figure of an explanation, read from its info string, drawn by the view.</summary>
public interface IFigure
{
    /// <summary>What it covers, in thousandths of an inch, so the view can make room and scale it.</summary>
    PaintRectangle Bounds { get; }

    /// <summary>Draws it, on the UI thread, with no part: <see cref="IPainter.Pins"/> is empty.</summary>
    void Draw(IPainter painter);

    /// <summary>
    /// The id of the part whose pins it tracks, for the game to tell it how they stand against what the tech expects; none by
    /// default, for a figure that ignores pin states.
    /// </summary>
    string? TrackedPartId => null;

    /// <summary>The numbers of the pins of <see cref="TrackedPartId"/> it highlights, so draws with a <see cref="PinState"/>; none by default.</summary>
    IReadOnlyCollection<int> TrackedPins => [];

    /// <summary>
    /// Draws it with the state of the pins it tracks, on the UI thread: a pin missing from <paramref name="pinStates"/>
    /// is <see cref="PinState.Pending"/>. By default ignores the states and draws as <see cref="Draw(IPainter)"/>.
    /// </summary>
    void Draw(IPainter painter, IReadOnlyDictionary<int, PinState> pinStates) => Draw(painter);
}

/// <summary>
/// The C# class of a mod, named by the <c>class</c> of its <c>mod.json</c>: what the mod adds beyond its
/// parts and techs. The mod loader makes one instance, with its public constructor without parameters,
/// when it loads the mod. Each member adds nothing by default.
/// </summary>
public interface IModClass
{
    /// <summary>The kinds of figure its explanations, and any other mod's, may draw.</summary>
    IReadOnlyList<IFigureKind> FigureKinds => [];

    /// <summary>Named values of its own, each prefixed with the mod's id.</summary>
    IReadOnlyList<NamedValue> Values => [];

    /// <summary>Its validations, each id prefixed with the mod's id, which its techs, and any other mod's, may carry.</summary>
    IReadOnlyList<IValidation> Validations => [];
}
