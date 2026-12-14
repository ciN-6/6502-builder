using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using RetroComputer.Game.Logic;

namespace RetroComputer.Game.Persistence;

/// <summary>
/// Reads and writes a saved file carrying an integer <c>schemaVersion</c>: an older file is migrated on its
/// JSON before it is read; a newer one is refused, and never written over.
/// </summary>
public static class VersionedFile
{
    /// <summary>The member every saved file carries its version in.</summary>
    public const string VersionMember = "schemaVersion";

    /// <summary>
    /// Reads the file at <paramref name="path"/>, or the previous one kept beside it when it is missing or
    /// cannot be read, as a write cut short between the two would leave them.
    /// </summary>
    /// <returns>What the file holds, or <see langword="null"/> when there is no such file.</returns>
    /// <exception cref="SaveRefusedException">The file is newer than the game, or neither it nor the previous one can be read.</exception>
    public static T? Read<T>(string path, SaveSchema schema, JsonTypeInfo<T> type)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(type);

        SaveRefusedException? unreadable = null;
        foreach (var candidate in (ReadOnlySpan<string>)[path, path + AtomicFile.BackupSuffix])
        {
            if (!File.Exists(candidate)) continue;
            try
            {
                var file = Migrated(candidate, schema);
                return JsonSerializer.Deserialize(file, type) ?? throw Unreadable(candidate);
            }
            catch (JsonException exception)
            {
                unreadable ??= Unreadable(candidate, exception);
            }
            catch (InvalidOperationException exception)
            {
                unreadable ??= Unreadable(candidate, exception);
            }
            catch (SaveRefusedException exception) when (exception.MessageKey == RejectionKeys.SaveUnreadable)
            {
                unreadable ??= exception;
            }
        }
        return unreadable is null ? null : throw unreadable;
    }

    /// <summary>The schema version of the file at <paramref name="path"/>, read alone; <see langword="null"/> if it cannot be read.</summary>
    public static int? VersionOf(string path)
    {
        try
        {
            return File.Exists(path) && JsonNode.Parse(File.ReadAllBytes(path)) is JsonObject file ? Version(file, path) : null;
        }
        catch (Exception exception) when (exception is JsonException or IOException or SaveRefusedException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Writes <paramref name="value"/> as the file at <paramref name="path"/>, at the schema's version, atomically
    /// (<see cref="AtomicFile"/>).
    /// </summary>
    /// <exception cref="SaveRefusedException">The file there is newer than the game: it is left as it is.</exception>
    public static void Write<T>(string path, T value, SaveSchema schema, JsonTypeInfo<T> type)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(type);

        if (VersionOf(path) is { } existing && existing > schema.Version)
            throw Newer(path);

        var contents = JsonSerializer.SerializeToNode(value, type) as JsonObject
            ?? throw new InvalidOperationException($"A saved file is a JSON object: {typeof(T).Name}.");
        var file = new JsonObject { [VersionMember] = schema.Version };
        foreach (var (name, member) in contents.ToList())
        {
            contents.Remove(name);
            file[name] = member;
        }
        AtomicFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(file, SaveFilesContext.Default.JsonObject));
    }

    private static JsonObject Migrated(string path, SaveSchema schema)
    {
        if (JsonNode.Parse(File.ReadAllBytes(path)) is not JsonObject file)
            throw Unreadable(path);

        var version = Version(file, path);
        if (version > schema.Version)
            throw Newer(path);
        for (; version < schema.Version; version++)
        {
            file = schema.Migrations[version - 1](file);
            file[VersionMember] = version + 1;
        }
        file.Remove(VersionMember);
        return file;
    }

    private static int Version(JsonObject file, string path) =>
        file[VersionMember] is JsonValue value && value.TryGetValue<int>(out var version) && version >= 1
            ? version
            : throw Unreadable(path);

    private static SaveRefusedException Newer(string path) =>
        new(RejectionKeys.SaveNewer, [EventArgument.Raw("file", Path.GetFileName(path))], path);

    private static SaveRefusedException Unreadable(string path, Exception? inner = null) =>
        new(RejectionKeys.SaveUnreadable, [EventArgument.Raw("file", Path.GetFileName(path))], path, inner);
}
