using System.Text.Json;

namespace Kitbelt.Tools.Agents;

/// <summary>What a settings file of an agent says, or why it can't be read.</summary>
/// <param name="Problem">In a few words, without anything from the file. Its text could be a key.</param>
internal sealed record SettingsFile<T>(T? Value, string? Problem) where T : class;

/// <summary>A mistake in a file, by its line. The messages of parsers quote the text next to it, so they aren't kept.</summary>
internal sealed class SettingsMistake(long? line) : Exception(line is null ? "can't be read" : $"can't be read: line {line}");

/// <summary>
/// Reads the settings of agents, and again only when a file changed. Of each one it remembers only what is shown,
/// never the text.
/// </summary>
internal sealed class SettingsFiles
{
    private const long MaxSize = 5 * 1024 * 1024;

    private readonly Dictionary<string, (DateTime Time, long Size, object File)> _known = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="understand">Always the same for one file.</param>
    /// <returns>Null when there is no such file.</returns>
    public SettingsFile<T>? Read<T>(string path, Func<string, T> understand) where T : class
    {
        try
        {
            var info = new FileInfo(path);

            if (!info.Exists)
            {
                _known.Remove(path);
                return null;
            }

            var (time, size) = (info.LastWriteTimeUtc, info.Length);

            if (_known.TryGetValue(path, out var known) && known.Time == time && known.Size == size)
            {
                return (SettingsFile<T>)known.File;
            }

            var file = size > MaxSize ? new(null, "too large to read") : Understand(AgentFiles.ReadAll(path), understand);
            _known[path] = (time, size, file);
            return file;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            // It may work again in a moment, so this isn't remembered.
            return new(null, "can't be read");
        }
    }

    private static SettingsFile<T> Understand<T>(string text, Func<string, T> understand) where T : class
    {
        try
        {
            return new(understand(text), null);
        }
        catch (SettingsMistake mistake)
        {
            return new(null, mistake.Message);
        }
    }

    /// <summary>Reads JSON, also with comments and with a comma behind the last value.</summary>
    /// <exception cref="SettingsMistake">It isn't JSON.</exception>
    public static JsonElement Json(string text)
    {
        // An empty file is one without settings.
        if (string.IsNullOrWhiteSpace(text))
        {
            return default;
        }

        try
        {
            using var document = JsonDocument.Parse(text, new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            return document.RootElement.Clone();
        }
        catch (JsonException problem)
        {
            throw new SettingsMistake(problem.LineNumber + 1);
        }
        catch (ArgumentException)
        {
            // Half an emoji, which .NET doesn't read.
            throw new SettingsMistake(line: null);
        }
    }
}

/// <summary>Takes values out of settings that may hold anything.</summary>
internal static class SettingsValues
{
    /// <summary>What is in an object, or nothing when it isn't one.</summary>
    public static IEnumerable<(string Name, JsonElement Value)> Entries(this JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        foreach (var entry in item.EnumerateObject())
        {
            string name;

            try
            {
                name = entry.Name;
            }
            catch (InvalidOperationException)
            {
                // Half an emoji, which .NET doesn't read.
                continue;
            }

            yield return (name, entry.Value);
        }
    }

    public static IEnumerable<JsonElement> Items(this JsonElement item) =>
        item.ValueKind == JsonValueKind.Array ? item.EnumerateArray() : [];

    /// <summary>The value with this name, or one without a kind.</summary>
    public static JsonElement ValueOf(this JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value) ? value : default;

    public static bool? YesOrNo(this JsonElement item, string name) => item.ValueOf(name).ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null,
    };

    /// <summary>The texts in a list.</summary>
    public static IReadOnlySet<string> TextsOf(this JsonElement item, string name) =>
        item.ValueOf(name).Items().Select(Text).OfType<string>().ToHashSet(StringComparer.Ordinal);

    public static string? Text(this JsonElement value)
    {
        try
        {
            return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
