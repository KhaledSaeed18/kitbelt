using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kitbelt.Core;

/// <summary>Reads a tool list from a JSON file, to try the app with other tools than its own.</summary>
public static class ToolFile
{
    /// <exception cref="ToolFileException">The file can't be read, with a message to show.</exception>
    public static IReadOnlyList<Tool> Read(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            var entries = JsonSerializer.Deserialize(file, ToolFileJson.Default.ToolEntryArray) ?? [];
            return [.. entries.Select(ToTool)];
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new ToolFileException(problem.Message, problem);
        }
    }

    private static Tool ToTool(ToolEntry? entry) => entry is null ? throw new ToolFileException("There is a null in the list, and not a tool.") : new()
    {
        Id = entry.Id,
        Name = entry.Name,
        Description = entry.Description,
        Group = ToolGroups.All.FirstOrDefault(group => group.Id == entry.Group)
            ?? throw new ToolFileException($"\"{entry.Name}\" has an unknown group, \"{entry.Group}\"."),
        Section = entry.Section,
        Icon = ToIcon(entry),
        OtherWords = [.. entry.OtherWords.Where(word => word is not null)],
    };

    private static string ToIcon(ToolEntry entry) =>
        ushort.TryParse(entry.Icon, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code)
            ? ((char)code).ToString()
            : throw new ToolFileException($"\"{entry.Name}\" has an icon that isn't a code such as \"E8A5\".");
}

public sealed class ToolFileException(string message, Exception? inner = null) : Exception(message, inner);

internal sealed record ToolEntry
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Description { get; init; }

    public required string Group { get; init; }

    public string? Section { get; init; }

    public required string Icon { get; init; }

    // Not init-only, because the JSON reader would forget the default.
    public IReadOnlyList<string> OtherWords { get; set; } = [];
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(ToolEntry[]))]
internal sealed partial class ToolFileJson : JsonSerializerContext;
