using System.Text;
using System.Text.Json;

namespace Kitbelt.Tools.Agents;

/// <summary>Where the agents keep what they write about their sessions.</summary>
internal sealed record AgentFolders(string Claude, string Codex, string OpenCode)
{
    /// <summary>The usual folders, or those that the agents are told to use instead.</summary>
    public static AgentFolders Find()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        return new(
            Chosen("CLAUDE_CONFIG_DIR") ?? Path.Combine(home, ".claude"),
            Chosen("CODEX_HOME") ?? Path.Combine(home, ".codex"),
            Path.Combine(Chosen("XDG_DATA_HOME") ?? Path.Combine(home, ".local", "share"), "opencode"));
    }

    /// <summary>Whether any agent was ever used on this PC.</summary>
    public bool Exist() => Directory.Exists(Claude) || Directory.Exists(Codex) || Directory.Exists(OpenCode);

    private static string? Chosen(string variable) =>
        Environment.GetEnvironmentVariable(variable) is { Length: > 0 } folder ? folder : null;
}

/// <summary>Reads files while an agent writes them. Nothing here ever changes one.</summary>
internal static class AgentFiles
{
    public static string ReadAll(string path)
    {
        using var file = Open(path);
        using var reader = new StreamReader(file);
        return reader.ReadToEnd();
    }

    /// <summary>The lines at the start of a file. The last one may be cut off.</summary>
    public static string[] FirstLines(string path, int maxBytes)
    {
        using var file = Open(path);
        return Lines(file, maxBytes);
    }

    /// <summary>The lines at the end of a file. The first one may be cut off.</summary>
    public static string[] LastLines(string path, int maxBytes)
    {
        using var file = Open(path);
        file.Position = Math.Max(0, file.Length - maxBytes);
        return Lines(file, maxBytes);
    }

    /// <returns>Null when it isn't an object, such as a line that is only half written.</returns>
    public static JsonElement? ReadObject(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.Clone() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>A text in an object, or null when there is none or it is empty.</summary>
    public static string? TextOf(this JsonElement item, string name)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return value.GetString() is { } text && !string.IsNullOrWhiteSpace(text) ? text : null;
        }
        catch (InvalidOperationException)
        {
            // An agent that shortens a text can cut an emoji in two, and .NET doesn't read the half.
            return null;
        }
    }

    public static long? NumberOf(this JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number)
            ? number
            : null;

    /// <summary>In one line, and short enough for a list.</summary>
    public static string Short(string text) =>
        Cut(string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)), 120);

    /// <summary>The start of a text that is too long. An emoji stays whole or is left out.</summary>
    public static string Cut(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        var length = char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength;
        return string.Concat(text.AsSpan(0, length).TrimEnd(), "…");
    }

    /// <summary>As Windows writes it, also when the agent wrote it with other slashes.</summary>
    public static string? Folder(string? path)
    {
        try
        {
            return path is { Length: > 0 } ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) : null;
        }
        catch (Exception problem) when (problem is ArgumentException or IOException or NotSupportedException)
        {
            return null;
        }
    }

    public static DateTime? FromMilliseconds(long? milliseconds)
    {
        try
        {
            return milliseconds is { } time ? DateTimeOffset.FromUnixTimeMilliseconds(time).UtcDateTime : null;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    public static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    private static string[] Lines(FileStream file, int maxBytes)
    {
        var bytes = new byte[maxBytes];
        var read = file.ReadAtLeast(bytes, maxBytes, throwOnEndOfStream: false);
        return Encoding.UTF8.GetString(bytes, 0, read).Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }
}
