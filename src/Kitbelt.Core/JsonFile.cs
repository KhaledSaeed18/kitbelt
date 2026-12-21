using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Kitbelt.Core;

/// <summary>
/// A small JSON file that the app writes and people may edit by hand. A file with a mistake in it
/// is never overwritten, so an edit can't get lost.
/// </summary>
/// <param name="isEdited">Whether people edit it. One that only the app writes starts over after a mistake.</param>
public sealed class JsonFile<T>(string path, JsonTypeInfo<T> type, bool isEdited = true)
    where T : class, new()
{
    private string? _text;

    // What is in the file isn't known, so writing could destroy it.
    private bool _isUnread;

    public string Path { get; } = path;

    /// <summary>What the file says, or the last version of it that could be read.</summary>
    public T Value { get; private set; } = new();

    /// <summary>Why the file can't be read or written, or null when all is well.</summary>
    public string? Problem { get; private set; }

    /// <summary>Whether another program was using the file when it was read. It is worth trying again.</summary>
    public bool IsInUse { get; private set; }

    /// <summary>Reads the file again. Returns whether anything is different now.</summary>
    public bool Load()
    {
        var before = (_text, Problem);
        IsInUse = false;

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
            _isUnread = false;
        }
        catch (JsonException) when (!isEdited)
        {
            Problem = null;
            _isUnread = false;
        }
        catch (JsonException mistake)
        {
            _isUnread = true;
            Problem = $"There is a mistake on line {mistake.LineNumber + 1}. "
                + "Until it is fixed, the last version is used and changes aren't saved.";
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            _isUnread = true;
            IsInUse = problem is IOException;
            Problem = problem.Message;
        }

        return before != (_text, Problem);
    }

    /// <summary>Writes the file. When that isn't possible right now, the next time includes this value too.</summary>
    public void Save(T value)
    {
        Value = value;

        if (_isUnread)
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
            Problem = null;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            Problem = problem.Message;
        }
    }
}
