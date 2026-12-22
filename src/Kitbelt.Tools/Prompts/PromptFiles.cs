using System.Text;

namespace Kitbelt.Tools.Prompts;

/// <summary>A prompt the user saved.</summary>
/// <param name="Path">Its file. The name of the file is the name of the prompt.</param>
/// <param name="Text">With \n at the end of each line, or null when the file can't be read.</param>
internal sealed record Prompt(string Path, string? Text)
{
    public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);

    /// <summary>Why there is no text, in a few words.</summary>
    public string? Problem { get; init; }
}

/// <summary>Prompts that are kept together, in a folder of their own.</summary>
/// <param name="Name">Null for those that are in no folder.</param>
internal sealed record PromptGroup(string? Name, IReadOnlyList<Prompt> Prompts);

/// <summary>
/// The saved prompts: one text file for each, so that any editor can open them and nothing is locked in.
/// </summary>
internal sealed class PromptFiles(string folder)
{
    private const long MaxSize = 1024 * 1024;

    // Other files would show wrong letters, and saving would keep them.
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    // The first is the one for new prompts.
    private static readonly string[] Endings = [".md", ".txt"];

    /// <summary>All prompts by name. A folder in the folder is a group, and those further down aren't read.</summary>
    public IReadOnlyList<PromptGroup> Read() =>
        Directory.Exists(folder)
            ?
            [
                .. Directory.EnumerateDirectories(folder)
                    .Order(StringComparer.CurrentCultureIgnoreCase)
                    .Select(inside => new PromptGroup(Path.GetFileName(inside), In(inside)))
                    .Prepend(new PromptGroup(null, In(folder)))
                    .Where(group => group.Prompts.Count > 0),
            ]
            : [];

    private static IReadOnlyList<Prompt> In(string place)
    {
        try
        {
            return
            [
                .. Directory.EnumerateFiles(place)
                    .Where(path => Endings.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)
                        && Path.GetFileNameWithoutExtension(path).Length > 0)
                    .Select(ReadOne)
                    .OrderBy(prompt => prompt.Name, StringComparer.CurrentCultureIgnoreCase),
            ];
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            // One folder that is closed or just went away is no reason to hide the others.
            return [];
        }
    }

    private static Prompt ReadOne(string path)
    {
        try
        {
            return new FileInfo(path).Length > MaxSize
                ? new(path, null) { Problem = "too large to read" }
                : new(path, WithSimpleLines(File.ReadAllText(path, Utf8)));
        }
        catch (DecoderFallbackException)
        {
            return new(path, null) { Problem = "not saved as UTF-8 text" };
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return new(path, null) { Problem = "can't be read right now" };
        }
    }

    private static string WithSimpleLines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');
}
