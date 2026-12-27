using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Code;

/// <summary>Reads the permissions of a file on Linux and macOS, in each way to write them.</summary>
public static partial class PermissionsTool
{
    private const int SetUser = 0b100_000_000_000;
    private const int SetGroup = 0b010_000_000_000;
    private const int Sticky = 0b001_000_000_000;

    private static readonly string[] Who = ["Owner", "Group", "Others"];

    public static TextTool Tool { get; } = new()
    {
        Id = "file-permissions",
        Command = "chmod",
        Name = "File permissions",
        Description = "What chmod 755 and rwxr-xr-x mean",
        Group = ToolGroups.Text,
        Section = "Make code",
        Icon = "\uE8D7",
        OtherWords = ["chmod", "file mode", "octal permissions", "rwx", "755", "644"],
        InputHint = "Type a number such as 755, letters such as rwxr-xr-x, or a line of ls -l",
        Fits = text => Letters().IsMatch(text) && text.TrimEnd().IndexOf('\n') < 0,
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        var text = input.Text.Trim();

        if (text.Length == 0)
        {
            return TextResult.Empty;
        }

        return Read(text) is { } mode ? new(Write(mode)) { Note = Remark(mode) }
            : new("") { Problem = new("This is no permission. One looks like 755, rwxr-xr-x or u=rwx,go=rx.", 0) { IsAboutAll = true } };
    }

    /// <summary>The twelve bits, or null.</summary>
    internal static int? Read(string text)
    {
        if (Number().Match(text) is { Success: true } number)
        {
            return Convert.ToInt32(number.Groups[1].Value, 8);
        }

        if (Letters().Match(text) is { Success: true } letters)
        {
            return FromLetters(letters.Groups[1].Value);
        }

        return Words().Match(text) is { Success: true } words ? FromWords(words.Groups[1].Value) : null;
    }

    private static int FromLetters(string letters)
    {
        var mode = 0;

        for (var at = 0; at < 9; at++)
        {
            // A capital S or T says that nobody may run it.
            mode = (mode << 1) | (letters[at] is '-' or 'S' or 'T' ? 0 : 1);
        }

        return mode
            | (letters[2] is 's' or 'S' ? SetUser : 0)
            | (letters[5] is 's' or 'S' ? SetGroup : 0)
            | (letters[8] is 't' or 'T' ? Sticky : 0);
    }

    /// <summary>Such as u=rwx,go=rx. What isn't named has no rights, because nobody knows what was there before.</summary>
    private static int FromWords(string words)
    {
        var mode = 0;

        foreach (var part in words.Split(','))
        {
            var sign = part.IndexOfAny(['=', '+']);
            var who = part[..sign] is { Length: > 0 } named && !named.Contains('a') ? named : "ugo";
            var rights = part[(sign + 1)..];
            var bits = (rights.Contains('r') ? 4 : 0) | (rights.Contains('w') ? 2 : 0) | (rights.Contains('x') ? 1 : 0);

            mode |= (who.Contains('u') ? bits << 6 : 0) | (who.Contains('g') ? bits << 3 : 0) | (who.Contains('o') ? bits : 0)
                | (rights.Contains('s') ? (who.Contains('u') ? SetUser : 0) | (who.Contains('g') ? SetGroup : 0) : 0)
                | (rights.Contains('t') ? Sticky : 0);
        }

        return mode;
    }

    private static string Write(int mode)
    {
        var number = Convert.ToString(mode, 8).PadLeft(3, '0');
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"Number    {number}\n");
        text.Append(CultureInfo.InvariantCulture, $"Letters   {InLetters(mode)}\n");
        text.Append(CultureInfo.InvariantCulture, $"Words     {InWords(mode)}\n");
        text.Append(CultureInfo.InvariantCulture, $"Command   chmod {number} file\n\n");

        for (var at = 0; at < 3; at++)
        {
            var bits = (mode >> (6 - (at * 3))) & 7;
            string[] rights = [.. (bits & 4) != 0 ? ["read"] : Array.Empty<string>(), .. (bits & 2) != 0 ? ["write"] : Array.Empty<string>(), .. (bits & 1) != 0 ? ["run"] : Array.Empty<string>()];
            text.Append(CultureInfo.InvariantCulture, $"{Who[at],-10}{(rights.Length == 0 ? "nothing" : string.Join(", ", rights))}\n");
        }

        if ((mode & SetUser) != 0)
        {
            text.Append("\nIt runs with the rights of its owner, whoever starts it (setuid).");
        }

        if ((mode & SetGroup) != 0)
        {
            text.Append("\nIt runs with the rights of its group. In a folder, new files get that group (setgid).");
        }

        if ((mode & Sticky) != 0)
        {
            text.Append("\nIn this folder, only the owner of a file can delete it (sticky).");
        }

        return text.Append("\nFor a folder, \"run\" means to go into it.").ToString();
    }

    private static string InLetters(int mode)
    {
        var letters = "rwxrwxrwx".Select((letter, at) => (mode & (1 << (8 - at))) != 0 ? letter : '-').ToArray();
        Mark(2, SetUser, 's');
        Mark(5, SetGroup, 's');
        Mark(8, Sticky, 't');
        return new(letters);

        void Mark(int at, int bit, char letter)
        {
            if ((mode & bit) != 0)
            {
                letters[at] = letters[at] == 'x' ? letter : char.ToUpperInvariant(letter);
            }
        }
    }

    private static string InWords(int mode)
    {
        var parts = Enumerable.Range(0, 3).Select(at =>
        {
            var bits = (mode >> (6 - (at * 3))) & 7;
            var special = at switch { 0 => (mode & SetUser) != 0 ? "s" : "", 1 => (mode & SetGroup) != 0 ? "s" : "", _ => (mode & Sticky) != 0 ? "t" : "" };
            return (Who: "ugo"[at], Rights: $"{((bits & 4) != 0 ? "r" : "")}{((bits & 2) != 0 ? "w" : "")}{((bits & 1) != 0 ? "x" : "")}{special}");
        });

        return string.Join(',', parts.GroupBy(part => part.Rights).Select(same => $"{string.Concat(same.Select(part => part.Who))}={same.Key}"));
    }

    private static string? Remark(int mode) =>
        (mode & 0b010) != 0 && (mode & Sticky) == 0 ? "Everybody can change it"
        : (mode & 0b111_111_111) switch
        {
            0b110_100_100 => "Usual for files",
            0b111_101_101 => "Usual for programs and folders",
            0b110_000_000 => "Usual for keys and secrets",
            _ => null,
        };

    [GeneratedRegex(@"\A(?:chmod\s+(?:-\w+\s+)*)?0?([0-7]{3,4})(?:\s+\S.*)?\z")]
    private static partial Regex Number();

    [GeneratedRegex(@"\A\s*[dlcbps-]?([r-][w-][xsS-][r-][w-][xsS-][r-][w-][xtT-])[.+@]?(?:\s|\z)")]
    private static partial Regex Letters();

    [GeneratedRegex(@"\A(?:chmod\s+(?:-\w+\s+)*)?((?:[ugoa]*[=+][rwxst]*)(?:,[ugoa]*[=+][rwxst]*)*)(?:\s+\S.*)?\z")]
    private static partial Regex Words();
}
