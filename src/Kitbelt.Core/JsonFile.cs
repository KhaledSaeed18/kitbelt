using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Kitbelt.Core;

/// <summary>
/// A small JSON file that the app writes and people may edit by hand. A file with a mistake in it
/// is never overwritten, so an edit can't get lost.
/// </summary>
public sealed class JsonFile<T>(string path, JsonTypeInfo<T> type)
    where T : class, new()
{
    private string? _text;

    public string Path { get; } = path;

    /// <summary>What the file says, or the last version of it that could be read.</summary>
    public T Value { get; private set; } = new();

    /// <summary>Why the file can't be read or written, or null when all is well.</summary>
    public string? Problem { get; private set; }

    /// <summary>Reads the file again. Returns whether anything is different now.</summary>
    public bool Load()
    {
        var before = (_text, Problem);

        try
        {
            if (File.Exists(Path))
            {
                var text = File.ReadAllText(Path);
                if (text != _text || Problem is not null)
                {
                    Value = JsonSerializer.Deserialize(text, type) ?? new T();
                    _text = text;
                }
            }

            Problem = null;
        }
        catch (JsonException mistake)
        {
            Problem = $"There is a mistake on line {mistake.LineNumber + 1}. "
                + "Until it is fixed, the last version is used and changes aren't saved.";
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            Problem = problem.Message;
        }

        return before != (_text, Problem);
    }

    public void Save(T value)
    {
        Value = value;

        if (Problem is not null)
        {
            return;
        }

        try
        {
            var text = JsonSerializer.Serialize(value, type);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);

            // Written next to the real file first, so a crash can't leave half a file behind.
            var draft = Path + ".new";
            File.WriteAllText(draft, text);
            File.Move(draft, Path, overwrite: true);
            _text = text;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            Problem = problem.Message;
        }
    }
}
