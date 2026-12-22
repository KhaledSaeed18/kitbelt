using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Agents;

/// <summary>
/// Says what a server or a hook starts or where it is. Commands and addresses often hold keys, so only the name of
/// the program and the host are ever taken from them, and neither when it isn't sure which part that is.
/// </summary>
internal static partial class WithoutSecrets
{
    private static readonly string[] Schemes = ["http", "https", "ws", "wss"];

    /// <param name="command">A program, also with its arguments behind it.</param>
    public static string Program(string command) => $"starts {NameOf(command) ?? "a program"}";

    public static string Address(string address) => $"at {HostOf(address) ?? "an address"}";

    /// <summary>For which tools a hook is, or null when it is for all or is written in an unusual way.</summary>
    public static string? Matcher(string matcher) => matcher != "*" && ToolNames().IsMatch(matcher) ? matcher : null;

    private static string? NameOf(string command)
    {
        command = command.Trim();

        if (OnDrive().IsMatch(command) && ProgramWithSpaces(command) is { } path)
        {
            return Path.GetFileName(path);
        }

        if (FirstWord(command) is not { } word)
        {
            return null;
        }

        if (word.Any(char.IsWhiteSpace))
        {
            // Quotes may be around a path, or around a whole command with its arguments.
            return OnDrive().IsMatch(word) && File.Exists(word) ? Path.GetFileName(word) : null;
        }

        var name = word[(word.LastIndexOfAny(['/', '\\']) + 1)..];

        // What looks like C:\Program is the start of a path with spaces.
        return PlainPath().IsMatch(word) && PlainName().IsMatch(name)
            && (word.Length == command.Length || !OnDrive().IsMatch(word) || Path.HasExtension(name))
                ? name
                : null;
    }

    /// <summary>A path without quotes, when there is a program with that name.</summary>
    private static string? ProgramWithSpaces(string command)
    {
        for (var end = command.IndexOf(' '); end >= 0; end = end + 1 < command.Length ? command.IndexOf(' ', end + 1) : -1)
        {
            if (File.Exists(command[..end]))
            {
                return command[..end];
            }
        }

        return command.Contains(' ') && File.Exists(command) ? command : null;
    }

    /// <summary>Up to the first space outside of quotes, as a shell reads it. Null when a quote is never closed.</summary>
    private static string? FirstWord(string command)
    {
        var word = new System.Text.StringBuilder();
        char? quote = null;

        foreach (var letter in command)
        {
            if (letter == quote)
            {
                quote = null;
            }
            else if (quote is null && letter is '"' or '\'')
            {
                quote = letter;
            }
            else if (quote is null && char.IsWhiteSpace(letter))
            {
                break;
            }
            else
            {
                word.Append(letter);
            }
        }

        return quote is null ? word.ToString() : null;
    }

    private static string? HostOf(string address)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)
            || !Schemes.Contains(uri.Scheme)
            || !PlainHost().IsMatch(uri.Host)
            // With a sign missing, a user name or a key can end up as a host without a dot.
            || !(uri.Host.Contains('.') || uri.Host == "localhost"))
        {
            return null;
        }

        // A password with a / in it ends the host too early, and then its start would be taken for the host.
        var isSure = uri.UserInfo.Length > 0
            ? address.Count(letter => letter == '@') == 1
            : !StrayAt().IsMatch(address);

        return isSure ? uri.Host : null;
    }

    [GeneratedRegex(@"^[A-Za-z]:[\\/]")]
    private static partial Regex OnDrive();

    /// <summary>Without = and other signs that belong to a value, and with a : only behind the letter of a drive.</summary>
    [GeneratedRegex(@"^([A-Za-z]:[\\/])?[\w.+\-/\\~${}%]+\z")]
    private static partial Regex PlainPath();

    [GeneratedRegex(@"^[A-Za-z0-9_.][A-Za-z0-9_.+\-]{0,59}\z")]
    private static partial Regex PlainName();

    [GeneratedRegex(@"^[A-Za-z0-9.\-]{1,120}\z")]
    private static partial Regex PlainHost();

    /// <summary>An @ is fine at the start of a name in a path, as in /@owner/server.</summary>
    [GeneratedRegex(@"[^/]@")]
    private static partial Regex StrayAt();

    /// <summary>Names with | or commas between them, and the signs of a pattern. Not Bash(...), which has arguments in it.</summary>
    [GeneratedRegex(@"^(?!.*\w\()(?!.*\w\s+\w)[\w|.*^$,()\- ]{1,60}\z")]
    private static partial Regex ToolNames();
}
