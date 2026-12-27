using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Requests;

/// <summary>
/// Reads requests as editors keep them in .http files: a line with the method and the address, headers, an empty line and
/// the body. Requests are apart by ###, and @name = value sets what {{name}} stands for.
/// </summary>
internal static partial class RequestFile
{
    public static IReadOnlyList<WrittenRequest> Parse(string text)
    {
        var lines = text.Split('\n');
        var starts = new int[lines.Length];

        for (var i = 1; i < lines.Length; i++)
        {
            starts[i] = starts[i - 1] + lines[i - 1].Length + 1;
        }

        var variables = new Dictionary<string, string>();
        var requests = new List<WrittenRequest>();
        string? name = null;
        var at = 0;

        while (at < lines.Length)
        {
            var line = lines[at].Trim();

            if (line.StartsWith("###", StringComparison.Ordinal))
            {
                name = line.TrimStart('#').Trim() is { Length: > 0 } given ? given : null;
                at++;
            }
            else if (Named().Match(line) is { Success: true } named)
            {
                name = named.Groups[1].Value;
                at++;
            }
            else if (line.Length == 0 || IsComment(line))
            {
                at++;
            }
            else if (Variable().Match(line) is { Success: true } variable)
            {
                variables[variable.Groups[1].Value] = Fill(variable.Groups[2].Value, at);
                at++;
            }
            else
            {
                requests.Add(ReadOne());
                name = null;
            }
        }

        return requests;

        WrittenRequest ReadOne()
        {
            var first = First().Match(lines[at].Trim());
            var method = first.Groups["method"].Success ? first.Groups["method"].Value.ToUpperInvariant() : "GET";
            var address = Fill(first.Groups["address"].Value, at);
            at++;

            // A long address can go on in the next lines, with one parameter in each.
            while (at < lines.Length && lines[at].Trim() is ['?' or '&', ..] more)
            {
                address += Fill(more, at++);
            }

            var headers = new List<KeyValuePair<string, string>>();

            for (; at < lines.Length && lines[at].Trim() is { Length: > 0 } line && !line.StartsWith("###", StringComparison.Ordinal); at++)
            {
                if (IsComment(line))
                {
                    continue;
                }

                if (Header().Match(line) is not { Success: true } header)
                {
                    throw new RequestMistake("This is no header. One looks like \"Accept: application/json\", and a body comes after an empty line.", starts[at]);
                }

                headers.Add(new(header.Groups[1].Value, Fill(header.Groups[2].Value, at)));
            }

            var body = new List<string>();

            for (; at < lines.Length && !lines[at].StartsWith("###", StringComparison.Ordinal); at++)
            {
                body.Add(Fill(lines[at].TrimEnd('\r'), at));
            }

            var written = string.Join('\n', body).Trim('\n');
            return new(method, address, headers, string.IsNullOrWhiteSpace(written) ? null : written) { Name = name };
        }

        string Fill(string value, int line) => Placeholder().Replace(value, found => found.Groups[1].Value switch
        {
            "$guid" or "$uuid" or "$random.uuid" => Guid.NewGuid().ToString(),
            "$timestamp" => DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture),
            var known when variables.TryGetValue(known, out var set) => set,
            var unknown => throw new RequestMistake(
                $"Nothing says what {unknown} is. A line above, such as \"@{unknown} = value\", does that.",
                starts[line] + Math.Max(0, lines[line].IndexOf(found.Value, StringComparison.Ordinal))),
        });
    }

    private static bool IsComment(string line) => line[0] == '#' || line.StartsWith("//", StringComparison.Ordinal);

    [GeneratedRegex(@"\A(?:#|//)\s*@name\s+(\S+)")]
    private static partial Regex Named();

    [GeneratedRegex(@"\A@([\w.-]+)\s*=\s*(.*)\z")]
    private static partial Regex Variable();

    [GeneratedRegex(@"\A(?:(?<method>[A-Za-z]+)\s+)?(?<address>.*?)(?:\s+HTTP/[0-9.]+)?\z")]
    private static partial Regex First();

    [GeneratedRegex(@"\A([!#$%&'*+.^_`|~0-9A-Za-z-]+)\s*:\s*(.*)\z")]
    private static partial Regex Header();

    [GeneratedRegex(@"\{\{\s*([^{}]+?)\s*\}\}")]
    private static partial Regex Placeholder();
}
