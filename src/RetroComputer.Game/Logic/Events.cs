using RetroComputer.Game.Drawers;

namespace RetroComputer.Game.Logic;

/// <summary>
/// A discrete fact the logic thread tells the view, on the events channel, which never loses one. Never
/// one per cycle. Text crosses as keys: the view translates and formats.
/// </summary>
public abstract record GameEvent;

/// <summary>A command the logic thread refused; nothing changed.</summary>
/// <param name="CommandId">The refused command's number.</param>
/// <param name="MessageKey">The key of the reason, such as <c>core.rejected.hole-occupied</c>.</param>
/// <param name="Arguments">The reason's arguments.</param>
public sealed record Rejected(long CommandId, string MessageKey, IReadOnlyList<EventArgument> Arguments) : GameEvent
{
    /// <summary>The argument with this name, or <see langword="null"/>.</summary>
    public EventArgument? Argument(string name)
    {
        foreach (var argument in Arguments)
        {
            if (argument.Name == name) return argument;
        }
        return null;
    }
}

/// <summary>The workbench was switched on.</summary>
/// <param name="Seed">The seed of this run.</param>
/// <param name="Replayed">Whether it is the seed of the last power-on, replayed.</param>
public sealed record PoweredOn(ulong Seed, bool Replayed) : GameEvent;

/// <summary>A short circuit started: two strong drivers of a net disagree. Told once, when it starts.</summary>
/// <param name="Time">When, in simulated nanoseconds since power-on.</param>
/// <param name="PlacedId">The id in the build of a part driving the net strongly.</param>
/// <param name="Pin">That part's pin on the net.</param>
public sealed record ShortCircuit(long Time, int PlacedId, int Pin) : GameEvent;

/// <summary>
/// The simulation fell behind the simulation speed asked for: the time it could not catch up is dropped.
/// Told once, when it starts falling behind.
/// </summary>
/// <param name="TargetSpeed">The simulation speed asked for.</param>
public sealed record SimulationLate(double TargetSpeed) : GameEvent;

/// <summary>A part threw an exception: its workbench was switched off. The same seed replays it.</summary>
/// <param name="ModId">The id of the mod the part comes from.</param>
/// <param name="PartId">The id of the part: <c>core.w65c02s</c>.</param>
/// <param name="PlacedId">Its id in the build.</param>
/// <param name="Exception">What it threw.</param>
public sealed record PartExceptionThrown(string ModId, string PartId, int PlacedId, Exception Exception) : GameEvent;

/// <summary>A tech unlocked: its batch is in the inventory and its money paid.</summary>
/// <param name="TechId">The tech's id: <c>core.the-bare-processor</c>.</param>
/// <param name="NameKey">The key of its translated name.</param>
public sealed record TechUnlocked(string TechId, string NameKey) : GameEvent;

/// <summary>A saved career was opened, every workbench switched off, in answer to an <see cref="OpenCareer"/> command.</summary>
/// <param name="CommandId">The number of the command that opened it.</param>
/// <param name="CareerId">The career's id.</param>
/// <param name="DrawerLayout">Where the panels of its drawers sat; <see langword="null"/> for the default arrangement.</param>
public sealed record CareerOpened(long CommandId, string CareerId, DrawerLayout? DrawerLayout) : GameEvent;

/// <summary>The career could not be saved; the game goes on and tries again at the next save.</summary>
/// <param name="CareerId">The career's id.</param>
/// <param name="MessageKey">The key of the reason: <see cref="DiskRefusedKey"/>, or a refusal of a saved file such as <see cref="RejectionKeys.SaveNewer"/>.</param>
/// <param name="Arguments">The reason's arguments.</param>
public sealed record SaveFailed(string CareerId, string MessageKey, IReadOnlyList<EventArgument> Arguments) : GameEvent
{
    /// <summary>The key of a save the disk refused: <c>{reason}</c>, raw.</summary>
    public const string DiskRefusedKey = "core.save-failed";
}

/// <summary>A named, typed argument of an event's message, which the view formats.</summary>
/// <param name="Name">Its name in the message, such as <c>hole</c> for <c>{hole}</c>.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Text">For <see cref="EventArgumentKind.Raw"/>, the text shown as is; for <see cref="EventArgumentKind.Key"/>, the key to translate.</param>
/// <param name="Number">For <see cref="EventArgumentKind.Number"/>, the number.</param>
public sealed record EventArgument(string Name, EventArgumentKind Kind, string Text, long Number)
{
    /// <summary>An identifier shown as is, never translated (<c>a13</c>, <c>core.w65c02s</c>).</summary>
    public static EventArgument Raw(string name, string text) => new(name, EventArgumentKind.Raw, text, 0);

    /// <summary>A key, translated in the current language (<c>core.part.breadboard</c>).</summary>
    public static EventArgument Key(string name, string key) => new(name, EventArgumentKind.Key, key, 0);

    /// <summary>A whole number, formatted for the language.</summary>
    public static EventArgument Integer(string name, long number) => new(name, EventArgumentKind.Number, "", number);
}

/// <summary>What a <see cref="EventArgument"/> is.</summary>
public enum EventArgumentKind
{
    /// <summary>An identifier shown as is.</summary>
    Raw,

    /// <summary>A key to translate.</summary>
    Key,

    /// <summary>A whole number to format.</summary>
    Number,
}
