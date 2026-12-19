namespace Kitbelt.Tools.Ports;

/// <summary>Makes the command of a process short enough for one line.</summary>
internal static class CommandText
{
    // More than a wide window shows. Some commands have many thousands of characters.
    private const int MaxLength = 400;

    /// <summary>
    /// What the program was told to do, because its name stands above. Without that, where the program
    /// is.
    /// </summary>
    public static string? Short(string command)
    {
        var text = string.Join(' ', command.Split(['\r', '\n', '\t', '\0'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        var end = EndOfProgram(text);
        var rest = text[end..].Trim(' ', '"');
        var shown = rest.Length > 0 ? text[end..].Trim() : text[..end].Trim(' ', '"');

        return shown.Length switch
        {
            0 => null,
            > MaxLength => shown[..MaxLength],
            _ => shown,
        };
    }

    private static int EndOfProgram(string text)
    {
        if (text.StartsWith('"'))
        {
            var quote = text.IndexOf('"', 1);
            return quote < 0 ? text.Length : quote + 1;
        }

        // Windows also starts programs whose path has spaces but no quotes.
        var exe = text.IndexOf(".exe ", StringComparison.OrdinalIgnoreCase);
        if (exe >= 0 && Path.IsPathRooted(text))
        {
            return exe + 4;
        }

        var space = text.IndexOf(' ');
        return space < 0 || text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Path.IsPathRooted(text)
            ? text.Length
            : space;
    }
}
