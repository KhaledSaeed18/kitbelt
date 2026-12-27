using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Links;

/// <param name="Target">A web address, a folder, a file, or an address that opens an app.</param>
public sealed record SavedLink(string Name, string Target)
{
    /// <summary>Whether it can be opened. A file can also be edited by hand.</summary>
    internal bool IsUsable => LinkTarget.Read(Target) == Target;
}

/// <summary>The links of the user, each with its name, in one file that is easy to read and edit.</summary>
internal sealed class LinkFile(string folder)
{
    // The page, search and an action may read or write it at the same time.
    private static readonly Lock OneAtATime = new();

    private readonly JsonFile<Dictionary<string, string?>> _file = new(System.IO.Path.Combine(folder, "links.json"), LinkJson.Readable.Links);

    public string Path => _file.Path;

    /// <summary>What is wrong with the file, or null.</summary>
    public string? Problem { get; private set; }

    /// <summary>The links by name.</summary>
    public IReadOnlyList<SavedLink> Read()
    {
        lock (OneAtATime)
        {
            _file.Load();
            Problem = _file.Problem;

            return
            [
                .. _file.Value
                    .Where(link => link.Key.Trim().Length > 0)
                    .Select(link => new SavedLink(link.Key, link.Value ?? ""))
                    .OrderBy(link => link.Name, StringComparer.CurrentCultureIgnoreCase),
            ];
        }
    }

    /// <summary>Saves a link, in place of the one from before if there is one.</summary>
    /// <returns>Why that isn't possible, or null when it is done.</returns>
    public string? Save(SavedLink link, SavedLink? before = null)
    {
        lock (OneAtATime)
        {
            var others = Read().Where(other => other.Name != before?.Name).ToArray();

            return Problem is not null ? $"links.json can't be read. {Problem}"
                : others.Any(other => other.Name.Equals(link.Name, StringComparison.CurrentCultureIgnoreCase)) ? $"There is already a link with the name {link.Name}."
                : Write([.. others, link]);
        }
    }

    /// <inheritdoc cref="Save"/>
    public string? Delete(SavedLink link)
    {
        lock (OneAtATime)
        {
            var others = Read().Where(other => other.Name != link.Name).ToArray();
            return Problem is not null ? $"links.json can't be read. {Problem}" : Write(others);
        }
    }

    private string? Write(IEnumerable<SavedLink> links)
    {
        _file.Save(links
            .OrderBy(link => link.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToDictionary(link => link.Name, link => (string?)link.Target));
        return _file.Problem is { } mistake ? $"This can't be saved. {mistake}" : null;
    }
}

[JsonSourceGenerationOptions(ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, WriteIndented = true)]
[JsonSerializable(typeof(Dictionary<string, string>), TypeInfoPropertyName = "Links")]
internal sealed partial class LinkJson : JsonSerializerContext
{
    private static LinkJson? _readable;

    /// <summary>Writes an &amp; in an address as it is, because people read the file.</summary>
    public static LinkJson Readable => _readable ??=
        new(new JsonSerializerOptions(Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
