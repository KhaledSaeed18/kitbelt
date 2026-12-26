using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Start;

/// <summary>
/// What the user wants to start for each project. It is in a file of its own in the folder with the settings, and
/// never in the project: a project from somebody else must not decide what Kitbelt starts.
/// </summary>
internal sealed class StartFile(string folder)
{
    private readonly JsonFile<Dictionary<string, string?[]?>> _file = new(System.IO.Path.Combine(folder, "start.json"), StartJson.Readable.Lines);

    public string Path => _file.Path;

    /// <summary>Reads the file again.</summary>
    /// <returns>What is wrong with it, or null.</returns>
    public string? Load()
    {
        _file.Load();
        return _file.Problem;
    }

    /// <summary>What was written down for a project, or nothing.</summary>
    public IReadOnlyList<string> LinesOf(string project) =>
        KeyOf(project) is { } key
            // Whoever writes null by hand means nothing.
            ? [.. (_file.Value[key] ?? []).SelectMany(line => (line ?? "").Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))]
            : [];

    /// <summary>Saves the lines of a project. Without any, it is as if there never were some.</summary>
    /// <returns>Why that isn't possible, or null when it is done.</returns>
    public string? Save(string project, IReadOnlyList<string> lines)
    {
        // Somebody may have edited the file in the meantime.
        if (Load() is { } problem)
        {
            return $"start.json can't be read. {problem}";
        }

        var all = new Dictionary<string, string?[]?>(_file.Value);
        all.Remove(KeyOf(project) ?? "");

        if (lines.Count > 0)
        {
            all[project] = [.. lines];
        }

        _file.Save(all);
        return _file.Problem is { } mistake ? $"This can't be saved. {mistake}" : null;
    }

    /// <summary>People write a folder in their own way, and Windows doesn't tell capital letters apart.</summary>
    private string? KeyOf(string project) =>
        _file.Value.Keys.FirstOrDefault(key =>
            System.IO.Path.TrimEndingDirectorySeparator(key.Replace('/', '\\')).Equals(project, StringComparison.OrdinalIgnoreCase));
}

[JsonSourceGenerationOptions(
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    RespectNullableAnnotations = true,
    WriteIndented = true)]
[JsonSerializable(typeof(Dictionary<string, string?[]?>), TypeInfoPropertyName = "Lines")]
internal sealed partial class StartJson : JsonSerializerContext
{
    private static StartJson? _readable;

    /// <summary>Writes quotes and other letters as they are, because people read the file.</summary>
    public static StartJson Readable => _readable ??=
        new(new JsonSerializerOptions(Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
