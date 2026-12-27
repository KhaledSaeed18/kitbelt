using System.Text;

namespace Kitbelt.Tools.Requests;

/// <summary>
/// Takes a command apart, as a shell would. It understands those that "Copy as cURL" of a browser writes, for Bash
/// and for the command line of Windows, and the line breaks of PowerShell. It runs nothing and looks up no variables.
/// </summary>
internal static class ShellWords
{
    public static IReadOnlyList<(string Text, int Position)> Split(string command)
    {
        // Only the command line of Windows puts a ^ in front of quotes and at the end of a line.
        var isWindows = command.Contains("^\"", StringComparison.Ordinal) || command.Contains("^\n", StringComparison.Ordinal) || command.Contains("^\r\n", StringComparison.Ordinal);
        var words = new List<(string, int)>();
        var word = new StringBuilder();
        var start = -1;
        var at = 0;

        while (at < command.Length)
        {
            var letter = command[at];

            if (letter is ' ' or '\t' or '\r' or '\n')
            {
                End();
                at++;
                continue;
            }

            if (letter is '\\' or '`' or '^' && LineBreakAfter(at) is > 0 and var next)
            {
                at = next;
                continue;
            }

            if (start < 0)
            {
                start = at;
            }

            if (isWindows)
            {
                at = TakeWindows(at);
            }
            else if (letter == '\'')
            {
                at = TakeUntil(at, '\'', isEscaped: false);
            }
            else if (letter == '$' && at + 1 < command.Length && command[at + 1] == '\'')
            {
                at = TakeAnsi(at + 2);
            }
            else if (letter == '"')
            {
                at = TakeUntil(at, '"', isEscaped: true);
            }
            else if (letter == '\\' && at + 1 < command.Length)
            {
                word.Append(command[at + 1]);
                at += 2;
            }
            else
            {
                word.Append(letter);
                at++;
            }
        }

        End();
        return words;

        void End()
        {
            if (start >= 0)
            {
                words.Add((word.ToString(), start));
                word.Clear();
                start = -1;
            }
        }

        int LineBreakAfter(int sign) =>
            command.AsSpan(sign + 1).StartsWith("\r\n") ? sign + 3 : command.AsSpan(sign + 1).StartsWith("\n") ? sign + 2 : 0;

        int TakeUntil(int from, char quote, bool isEscaped)
        {
            for (var i = from + 1; i < command.Length; i++)
            {
                if (command[i] == quote)
                {
                    return i + 1;
                }

                if (isEscaped && command[i] == '\\' && i + 1 < command.Length)
                {
                    if (LineBreakAfter(i) is > 0 and var behind)
                    {
                        i = behind - 1;
                        continue;
                    }

                    if (command[i + 1] is '"' or '\\' or '$' or '`')
                    {
                        i++;
                    }
                }

                word.Append(command[i]);
            }

            throw new RequestMistake($"The quote {quote} that begins here has no end.", from);
        }

        // $'...' of Bash, with \n, \' and \u0021 in it.
        int TakeAnsi(int from)
        {
            for (var i = from; i < command.Length; i++)
            {
                if (command[i] == '\'')
                {
                    return i + 1;
                }

                if (command[i] != '\\' || i + 1 == command.Length)
                {
                    word.Append(command[i]);
                    continue;
                }

                i++;
                var digits = command[i] switch { 'u' => 4, 'x' => 2, _ => 0 };

                if (digits > 0
                    && i + digits < command.Length
                    && ushort.TryParse(command.AsSpan(i + 1, digits), System.Globalization.NumberStyles.AllowHexSpecifier, null, out var code))
                {
                    word.Append((char)code);
                    i += digits;
                    continue;
                }

                word.Append(command[i] switch { 'n' => '\n', 'r' => '\r', 't' => '\t', var other => other });
            }

            throw new RequestMistake("The quote ' that begins here has no end.", from - 1);
        }

        // A browser writes ^" for a quote, ^\^" for a quote inside, and ^ in front of every other sign.
        int TakeWindows(int from)
        {
            var isQuoted = false;
            var i = from;

            for (; i < command.Length; i++)
            {
                var sign = command[i];

                if (sign == '^' && i + 1 < command.Length)
                {
                    if (LineBreakAfter(i) is > 0 and var behind)
                    {
                        // In quotes, an empty line behind it stands for a line break of the text.
                        if (isQuoted)
                        {
                            word.Append('\n');
                            i = command.AsSpan(behind).StartsWith("\r\n") ? behind + 1 : command.AsSpan(behind).StartsWith("\n") ? behind : behind - 1;
                            continue;
                        }

                        break;
                    }

                    sign = command[++i];
                }

                if (sign == '\\' && (command.AsSpan(i + 1).StartsWith("\"") || command.AsSpan(i + 1).StartsWith("^\"")))
                {
                    word.Append('"');
                    i += command[i + 1] == '^' ? 2 : 1;
                }
                else if (sign == '\\' && command.AsSpan(i + 1).StartsWith("^\\"))
                {
                    word.Append('\\');
                    i += 2;
                }
                else if (sign == '"')
                {
                    isQuoted = !isQuoted;
                }
                else if (!isQuoted && sign is ' ' or '\t' or '\r' or '\n' && !isQuoted)
                {
                    break;
                }
                else
                {
                    word.Append(sign);
                }
            }

            return isQuoted ? throw new RequestMistake("The quote \" that begins here has no end.", from) : i;
        }
    }
}
