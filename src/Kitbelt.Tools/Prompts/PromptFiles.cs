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
/// <param name="recycle">Moves a file to the Recycle Bin, or returns false where there is none.</param>
internal sealed class PromptFiles(string folder, Func<string, bool>? recycle = null)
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

    /// <summary>Saves a new prompt.</summary>
    /// <returns>Why that isn't possible, or null when it is done.</returns>
    public string? Add(string name, string text) => Try(() =>
    {
        name = NameFor(name, text);

        if (Problem(folder, name, text, own: null) is { } problem)
        {
            return problem;
        }

        Directory.CreateDirectory(folder);

        // This fails when another program was faster, instead of replacing its file.
        Write(Path.Combine(folder, name + Endings[0]), text, Environment.NewLine, overwrite: false);
        return null;
    });

    /// <summary>Saves a prompt that was changed, also under another name.</summary>
    /// <param name="before">As it was when the user started to change it.</param>
    public string? Change(Prompt before, string name, string text) => Try(() =>
    {
        var place = Path.GetDirectoryName(before.Path)!;
        name = NameFor(name, text);

        if (Problem(place, name, text, before.Path) is { } problem)
        {
            return problem;
        }

        if (!File.Exists(before.Path))
        {
            return "The file of this prompt is gone. Copy your text, and save it as a new prompt.";
        }

        if (ReadOne(before.Path).Text != before.Text)
        {
            return "Another program changed this prompt in the meantime. Copy your text, close this and open the prompt again.";
        }

        var lineEnd = File.ReadAllText(before.Path, Utf8).Contains("\r\n") ? "\r\n" : "\n";
        var path = Path.Combine(place, name + Path.GetExtension(before.Path));

        if (path != before.Path)
        {
            File.Move(before.Path, path);
        }

        try
        {
            if (WithSimpleLines(text) != before.Text)
            {
                Write(path, text, lineEnd, overwrite: true);
            }
        }
        catch when (path != before.Path)
        {
            // All of it or nothing, so that it can be tried again.
            File.Move(path, before.Path);
            throw;
        }

        return null;
    });

    /// <summary>Moves a prompt to the Recycle Bin. Where there is none it stays, and the answer is false.</summary>
    public bool Recycle(Prompt prompt) => (recycle ?? RecycleBin.TryMove)(prompt.Path);

    public static void DeleteForGood(Prompt prompt) => File.Delete(prompt.Path);

    private static string NameFor(string name, string text) =>
        string.IsNullOrWhiteSpace(name) ? PromptName.From(WithSimpleLines(text)) : name.Trim();

    private static string? Problem(string place, string name, string text, string? own)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "There is no text yet.";
        }

        if (Encoding.UTF8.GetByteCount(text) > MaxSize / 2)
        {
            return "This text is too long for a prompt.";
        }

        if (PromptName.Problem(name) is { } problem)
        {
            return problem;
        }

        // Windows doesn't tell capital letters apart, and two rows with one name would be confusing.
        return Directory.Exists(place) && Directory.EnumerateFiles(place).Any(path =>
            !path.Equals(own, StringComparison.OrdinalIgnoreCase)
            && Endings.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)
            && Path.GetFileNameWithoutExtension(path).Equals(name, StringComparison.OrdinalIgnoreCase))
            ? $"There is already a prompt with the name \"{name}\"."
            : null;
    }

    /// <summary>Written next to the real file first, so a crash can't leave half a text behind.</summary>
    private static void Write(string path, string text, string lineEnd, bool overwrite)
    {
        var bytes = Utf8.GetBytes(WithSimpleLines(text).Replace("\n", lineEnd));
        var draft = path + ".new";

        try
        {
            File.WriteAllBytes(draft, bytes);
            File.Move(draft, path, overwrite);
        }
        catch
        {
            File.Delete(draft);
            throw;
        }
    }

    private static string? Try(Func<string?> save)
    {
        try
        {
            return save();
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or EncoderFallbackException)
        {
            return $"This can't be saved. {problem.Message}";
        }
    }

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
