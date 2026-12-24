namespace Kitbelt.Core;

/// <summary>
/// What a background tool keeps, as one line that people can read and change. It stays when the tool is
/// off, and Kitbelt remembers it. The tool may change it too, from a thread of its own.
/// </summary>
/// <param name="name">The heading above the box.</param>
/// <param name="hint">An example, shown while the box is empty.</param>
/// <param name="read">Writes it the usual way. Throws a <see cref="FormatException"/> that says what is wrong.</param>
public sealed class BackgroundText(string name, string hint, Func<string, string> read)
{
    private volatile string _value = "";

    /// <summary>Raised on the thread that changed it.</summary>
    public event Action? Changed;

    public string Name { get; } = name;

    public string Hint { get; } = hint;

    public string Value => _value;

    /// <returns>Null, or why the text can't be used. Then the old one stays.</returns>
    public string? Use(string text)
    {
        string value;

        try
        {
            value = read(text);
        }
        catch (FormatException mistake)
        {
            return mistake.Message;
        }

        if (value != _value)
        {
            _value = value;
            Changed?.Invoke();
        }

        return null;
    }
}
