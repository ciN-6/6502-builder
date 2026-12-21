using System.Text.Json.Nodes;

namespace RetroComputer.Game.Persistence;

/// <summary>
/// Turns a file of one schema version into the next, on its JSON before it is read: pure, it only reads and
/// rewrites the tree it is given.
/// </summary>
/// <param name="file">The file's JSON at the version the migration starts from.</param>
/// <returns>The file's JSON at the next version.</returns>
public delegate JsonObject Migration(JsonObject file);

/// <summary>
/// The schema of one kind of saved file: its migrations, from which its current version follows. Migration
/// <c>i</c> (from 0) turns version <c>i + 1</c> into version <c>i + 2</c>; with none, the version is 1.
/// </summary>
/// <remarks>
/// Before the first published release (the first <c>v*</c> tag) the format changes freely at version 1; from
/// it on, each change ships with a migration and an old-version file in the tests (ADR-0005).
/// </remarks>
public sealed class SaveSchema
{
    /// <param name="migrations">The migrations, oldest first.</param>
    public SaveSchema(IReadOnlyList<Migration>? migrations = null)
    {
        Migrations = [.. migrations ?? []];
    }

    /// <summary>The migrations, oldest first.</summary>
    public IReadOnlyList<Migration> Migrations { get; }

    /// <summary>The version this game writes, and the newest it reads.</summary>
    public int Version => Migrations.Count + 1;
}

/// <summary>The schemas of every saved file, as this version of the game knows them.</summary>
/// <param name="Career">Of <c>career.json</c>.</param>
/// <param name="Workbench">Of a workbench's file.</param>
/// <param name="Settings">Of <c>settings.json</c>.</param>
public sealed record SaveSchemas(SaveSchema Career, SaveSchema Workbench, SaveSchema Settings)
{
    /// <summary>The game's own.</summary>
    public static SaveSchemas Current { get; } = new(
        new SaveSchema([CareerMigrations.OneGradePerCopy]), new SaveSchema(), new SaveSchema());
}
