using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Explanations;

/// <summary>
/// The texts of the hints (Docs/architecture.md, "A tech's explanation"): what a judge saw, from the keys of the gap it
/// kept, and the written pointers of a tech, keys of <c>lang/&lt;language&gt;.json</c> in the inline subset of an
/// explanation's markup with its named values. Each is read into a paragraph in the player's language when it is shown;
/// a text that cannot be read falls back to English, else shows as it is written.
/// </summary>
public sealed class TechHints
{
    /// <summary>What a judge saw when it broke a streak: <c>{validation}</c> (name key), <c>{seen}</c>, the gap's text.</summary>
    public const string SeenKey = "core.ui.hint.seen";

    /// <summary>A judge whose interface part is not on the running main build: <c>{validation}</c>, <c>{part}</c> (name keys).</summary>
    public const string NotWatchingKey = "core.ui.hint.not-watching";

    /// <summary>A judge watching that has seen no streak start: <c>{validation}</c>, <c>{part}</c> (name keys).</summary>
    public const string NoStreakKey = "core.ui.hint.no-streak";

    /// <summary>A judge watching a streak under way, with no gap yet: <c>{validation}</c>, <c>{part}</c> (name keys).</summary>
    public const string UnderWayKey = "core.ui.hint.under-way";

    /// <summary>Every key of the hints' own texts.</summary>
    public static IReadOnlyList<string> Keys { get; } = [SeenKey, NotWatchingKey, NoStreakKey, UnderWayKey];

    private readonly TechTree _techs;

    /// <param name="techs">The techs, whose data lists their pointers, and their validations.</param>
    /// <param name="context">What the texts are read against: parts, named values, the localizer.</param>
    public TechHints(TechTree techs, ExplanationContext context)
    {
        ArgumentNullException.ThrowIfNull(techs);
        ArgumentNullException.ThrowIfNull(context);
        _techs = techs;
        Context = context;
    }

    /// <summary>What the texts are read against.</summary>
    public ExplanationContext Context { get; }

    private Localizer Localizer => Context.Localizer;

    /// <summary>The keys of the written pointers of <paramref name="techId"/>, each more precise than the last; none for an unknown tech.</summary>
    public IReadOnlyList<string> PointersOf(string techId) => _techs.TryGet(techId, out var tech) ? tech.Hints : [];

    /// <summary>The ids of the validations of <paramref name="techId"/> that some mod gives, which judges watch.</summary>
    public IReadOnlyList<string> ValidationsOf(string techId) =>
        _techs.TryGet(techId, out var tech) ? [.. tech.Validations.Where(id => _techs.TryGetValidation(id, out _))] : [];

    /// <summary>The written pointer <paramref name="key"/> in the player's language.</summary>
    public Paragraph Pointer(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Read(key, Localizer.Find(key), english: () => Localizer.TextIn(Localization.Localizer.English, key));
    }

    /// <summary>What a judge saw, in the player's language: the gap it kept, or that it saw none, and why it could not.</summary>
    public Paragraph Seen(WhatTheJudgeSaw seen)
    {
        ArgumentNullException.ThrowIfNull(seen);
        var validation = _techs.TryGetValidation(seen.ValidationId, out var given) ? given.NameKey : seen.ValidationId;
        var name = MessageArgument.Key("validation", validation);
        var part = MessageArgument.Key("part", seen.InterfacePartNameKey);
        var message = seen switch
        {
            { LastGap: { } gap } => new Message(SeenKey, name, MessageArgument.Raw("seen", Localizer.Format(new Message(
                gap.Key, MessageArgument.Number("expected", gap.Expected), MessageArgument.Number("received", gap.Received))))),
            { IsWatching: false } => new Message(NotWatchingKey, name, part),
            { IsStreakOpen: false } => new Message(NoStreakKey, name, part),
            _ => new Message(UnderWayKey, name, part),
        };

        var text = Localizer.Format(message);
        return Read(message.Key, (text, Localizer.Find(message.Key)?.Language ?? Localization.Localizer.English), english: null);
    }

    /// <summary>
    /// The errors of every pointer of every tech written in <paramref name="language"/>, before any fallback, a missing
    /// text included; the file of each is the pointer's key.
    /// </summary>
    public IReadOnlyList<ExplanationError> Errors(string language)
    {
        ArgumentNullException.ThrowIfNull(language);
        var errors = new List<ExplanationError>();
        foreach (var tech in _techs.Techs)
        {
            foreach (var key in tech.Hints)
            {
                if (Localizer.TextIn(language, key) is not { } text)
                    errors.Add(new ExplanationError(key, 1, 1, $"the hint of {tech.Id} has no text in '{language}'."));
                else
                    errors.AddRange(ExplanationReader.ReadInline(text, key, language, Context).Errors);
            }
        }
        return errors;
    }

    /// <summary>A text read into a paragraph; if it cannot be, its English text if that can, else the text as it is.</summary>
    private Paragraph Read(string key, (string Text, string Language)? found, Func<string?>? english)
    {
        if (found is not { } text)
            return new Paragraph([new PlainText(key)]);

        if (ParagraphOf(ExplanationReader.ReadInline(text.Text, key, text.Language, Context)) is { } read)
            return read;
        if (text.Language != Localization.Localizer.English && english?.Invoke() is { } fallback
            && ParagraphOf(ExplanationReader.ReadInline(fallback, key, Localization.Localizer.English, Context)) is { } englishRead)
            return englishRead;
        return new Paragraph([new PlainText(text.Text)]);
    }

    private static Paragraph? ParagraphOf(ExplanationReading reading) =>
        reading.Document is { } document
            ? document.Blocks.OfType<Paragraph>().FirstOrDefault() ?? new Paragraph([])
            : null;
}
