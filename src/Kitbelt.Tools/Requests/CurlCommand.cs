using System.Text;

namespace Kitbelt.Tools.Requests;

/// <summary>Reads a command for cURL, such as a browser gives it with "Copy as cURL".</summary>
internal static class CurlCommand
{
    // What changes only how cURL writes or connects.
    private static readonly HashSet<string> WithoutValue =
    [
        "--compressed", "-s", "--silent", "-S", "--show-error", "-v", "--verbose", "-i", "--include", "-L", "--location", "-k", "--insecure",
        "-f", "--fail", "--fail-with-body", "-N", "--no-buffer", "-g", "--globoff", "-#", "--progress-bar", "--http1.1", "--http2", "--http3", "-O",
        "--remote-name", "--path-as-is", "--no-keepalive", "-4", "-6", "--ipv4", "--ipv6",
    ];

    private static readonly HashSet<string> WithValue =
    [
        "-o", "--output", "-m", "--max-time", "--connect-timeout", "--retry", "-w", "--write-out", "--max-redirs", "-c", "--cookie-jar", "--retry-delay",
    ];

    private static readonly Dictionary<string, string> LongNames = new()
    {
        ["-X"] = "--request", ["-H"] = "--header", ["-d"] = "--data", ["-u"] = "--user", ["-A"] = "--user-agent", ["-e"] = "--referer",
        ["-b"] = "--cookie", ["-G"] = "--get", ["-I"] = "--head", ["-F"] = "--form",
    };

    public static bool IsOne(string text) => text.AsSpan().TrimStart().StartsWith("curl ") || text.AsSpan().TrimStart().StartsWith("curl.exe ");

    /// <summary>The same, but not for a search such as "curl to python". An address has at least one of these signs.</summary>
    public static bool IsPasted(string text) => IsOne(text) && text.AsSpan().ContainsAny('.', '/', ':');

    /// <exception cref="RequestMistake">It isn't complete, or does something else than a request with a text.</exception>
    public static WrittenRequest Parse(string command)
    {
        var words = ShellWords.Split(command);
        var headers = new List<KeyValuePair<string, string>>();
        var data = new List<string>();
        string? method = null;
        (string Text, int Position)? address = null;
        var inAddress = false;
        var isJson = false;

        for (var at = 1; at < words.Count; at++)
        {
            var (word, position) = words[at];

            if (word is "|" or ">" or "&&" or ";")
            {
                break;
            }

            if (word.Length < 2 || word[0] != '-')
            {
                if (address is not null)
                {
                    throw new RequestMistake("There is more than one address here. Put quotes around a text with spaces.", position);
                }

                address = (word, position);
                continue;
            }

            var option = word;
            string? value = null;

            if (word[1] != '-' && word.Length > 2)
            {
                // Such as -XPOST, or several short ones in one word, such as -sSL.
                if (LongNames.ContainsKey(word[..2]) && word[..2] is not ("-G" or "-I"))
                {
                    (option, value) = (word[..2], word[2..]);
                }
                else if (word.Skip(1).All(letter => WithoutValue.Contains($"-{letter}")))
                {
                    continue;
                }
            }

            option = LongNames.GetValueOrDefault(option, option);

            if (WithoutValue.Contains(option))
            {
                continue;
            }

            string Value()
            {
                if (value is null && ++at >= words.Count)
                {
                    throw new RequestMistake($"Something is missing behind {word}.", position);
                }

                return value ?? words[at].Text;
            }

            if (WithValue.Contains(option))
            {
                Value();
                continue;
            }

            switch (option)
            {
                case "--request":
                    method = Value().ToUpperInvariant();
                    break;

                case "--url":
                    address = (Value(), position);
                    break;

                case "--header":
                    var header = Value();

                    if (header.IndexOf(':') is > 0 and var colon)
                    {
                        headers.Add(new(header[..colon].Trim(), header[(colon + 1)..].Trim()));
                    }

                    break;

                case "--user":
                    headers.Add(new("Authorization", "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(Value()))));
                    break;

                case "--user-agent":
                    headers.Add(new("User-Agent", Value()));
                    break;

                case "--referer":
                    headers.Add(new("Referer", Value()));
                    break;

                case "--cookie":
                    headers.Add(new("Cookie", Value()));
                    break;

                case "--data" or "--data-raw" or "--data-binary" or "--data-ascii" or "--json":
                    var text = Value();
                    isJson |= option == "--json";

                    if (option != "--data-raw" && text.StartsWith('@'))
                    {
                        throw new RequestMistake("The body is in a file here. Put its text in place of the @ and the name.", position);
                    }

                    data.Add(text);
                    break;

                case "--data-urlencode":
                    var pair = Value();
                    var equals = pair.IndexOf('=');
                    data.Add(equals < 0 ? Uri.EscapeDataString(pair)
                        : (equals == 0 ? "" : pair[..(equals + 1)]) + Uri.EscapeDataString(pair[(equals + 1)..]));
                    break;

                case "--get":
                    inAddress = true;
                    break;

                case "--head":
                    method ??= "HEAD";
                    break;

                case "--form":
                    throw new RequestMistake("Forms with files aren't possible here yet.", position);

                default:
                    throw new RequestMistake($"Kitbelt doesn't know {option}.", position);
            }
        }

        if (address is not { } found)
        {
            throw new RequestMistake("The address is missing.", 0);
        }

        var body = data.Count == 0 ? null : string.Join(isJson ? "" : "&", data);
        var url = found.Text;

        if (inAddress && body is not null)
        {
            url += (url.Contains('?') ? "&" : "?") + body;
            body = null;
        }

        void Assume(string name, string value)
        {
            if (!headers.Exists(one => one.Key.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                headers.Add(new(name, value));
            }
        }

        if (body is not null)
        {
            Assume("Content-Type", isJson ? "application/json" : "application/x-www-form-urlencoded");
        }

        if (isJson)
        {
            Assume("Accept", "application/json");
        }

        return new(method ?? (body is null ? "GET" : "POST"), url, headers, body);
    }
}
