using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// How a placed part is called on screen, from its model's name key and the <b>Name</b> the player gave it, if any. The Name is
/// raw: switching language re-translates the model, never the Name.
/// </summary>
public static class PartCalled
{
    /// <summary>The key of "Reset (Push button)": <c>{name}</c> raw and <c>{model}</c>, the model's name key.</summary>
    public const string NamedKey = "core.ui.part.named";

    /// <summary>The key of a Name alone, as a Control panel section's title: <c>{name}</c> raw.</summary>
    public const string TitleKey = "core.ui.part.name";

    /// <summary>Its Name beside its model, as messages about the part say it ("Reset (Push button)"); the model alone with no Name.</summary>
    public static Message Called(string? name, string nameKey) =>
        name is null ? new Message(nameKey) : new Message(NamedKey, MessageArgument.Raw("name", name), MessageArgument.Key("model", nameKey));

    /// <summary>Its Name alone, or the model's name with no Name: what a section of the Control panel is titled by.</summary>
    public static Message Titled(string? name, string nameKey) =>
        name is null ? new Message(nameKey) : new Message(TitleKey, MessageArgument.Raw("name", name));

    /// <summary>
    /// A message of the logic thread, its arguments turned for the view: when it names a part by its model's key (<c>part</c>) and
    /// its Name beside it (<see cref="EventArgument.PartNameArgument"/>), the <c>part</c> argument becomes "Name (Model)".
    /// </summary>
    public static Message Of(string key, IReadOnlyList<EventArgument> arguments)
    {
        EventArgument? name = null;
        foreach (var argument in arguments)
        {
            if (argument.Name == EventArgument.PartNameArgument && argument.Kind == EventArgumentKind.Raw)
                name = argument;
        }

        var converted = new List<MessageArgument>(arguments.Count);
        foreach (var argument in arguments)
        {
            if (ReferenceEquals(argument, name))
                continue;
            converted.Add(name is not null && argument is { Name: "part", Kind: EventArgumentKind.Key }
                ? MessageArgument.Message("part", Called(name.Text, argument.Text))
                : WorkbenchViewModel.ToMessageArgument(argument));
        }
        return new Message(key, converted);
    }
}
