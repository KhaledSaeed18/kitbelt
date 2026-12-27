using System.Globalization;
using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.Url;

namespace Kitbelt.Tools.UrlParts;

/// <summary>Shows a web address in its parts, each one decoded.</summary>
public static partial class UrlPartsTool
{
    private static readonly Dictionary<string, string> UsualPorts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["http"] = "80", ["https"] = "443", ["ws"] = "80", ["wss"] = "443", ["ftp"] = "21", ["ssh"] = "22",
    };

    public static TextTool Tool { get; } = new()
    {
        Id = "url-parts",
        Name = "URL parts",
        Description = "See the parts of a web address",
        Group = ToolGroups.Text,
        Section = "Test and inspect",
        Icon = "\uE774",
        OtherWords = ["query string", "parameters", "parse url", "link parts"],
        InputHint = "Paste a web address",
        KeepLines = true,
        Fits = text => WithParameters().IsMatch(text),
        Run = Run,
    };

    [GeneratedRegex(@"\A\s*[a-z][a-z0-9+.-]*://[^\s?]+\?[^\s=]+=\S*\s*\z", RegexOptions.IgnoreCase)]
    private static partial Regex WithParameters();

    /// <summary>From https://www.rfc-editor.org/rfc/rfc3986#appendix-B, with the parts of the server.</summary>
    [GeneratedRegex(
        @"\A(?:(?<scheme>[a-z][a-z0-9+.-]*):(?=//|[^0-9]))?(?://(?:(?<user>[^/?#@]*)@)?(?<host>\[[^\]]*\]|[^/?#:]*)(?::(?<port>[0-9]*))?(?=[/?#]|\z))?(?<path>[^?#]*)(?:\?(?<query>[^#]*))?(?:\#(?<fragment>.*))?\z",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Parts();

    private static TextResult Run(TextInput input)
    {
        var text = input.Text.Trim().Trim('"', '\'', '<', '>');

        if (text.Length == 0)
        {
            return TextResult.Empty;
        }

        var start = input.Text.IndexOf(text, StringComparison.Ordinal);

        if (text.IndexOfAny([' ', '\t', '\r', '\n']) is >= 0 and var space)
        {
            return new("") { Problem = new("A web address has no spaces or line breaks. A space is written as %20.", start + space) };
        }

        // Without https:// it is meant as one too, as in a browser.
        if (!Scheme().IsMatch(text) && WithServer().IsMatch(text))
        {
            text = "//" + text;
        }

        var parts = Parts().Match(text);

        if (!parts.Success)
        {
            return new("") { Problem = new("This isn't a web address. One looks like https://example.com/path?name=value.", start) };
        }

        var scheme = parts.Groups["scheme"].Value.ToLowerInvariant();
        var lines = new List<(string Name, string Value)>();
        Add("Scheme", scheme);
        Add("User", Decode(parts.Groups["user"].Value.Split(':')[0]));
        Add("Password", parts.Groups["user"].Value.Contains(':') ? "yes, in plain text" : "");
        Add("Host", Host(parts.Groups["host"].Value));
        Add("Port", parts.Groups["port"].Value is { Length: > 0 } port ? port
            : parts.Groups["host"].Length > 0 && UsualPorts.TryGetValue(scheme, out var usual) ? $"{usual}, as usual" : "");
        Add("Path", Decode(parts.Groups["path"].Value));
        Add("Fragment", Decode(parts.Groups["fragment"].Value));

        var width = lines.Count == 0 ? 0 : lines.Max(line => line.Name.Length) + 2;
        var result = string.Join('\n', lines.Select(line => line.Name.PadRight(width) + line.Value));
        var parameters = Parameters(parts.Groups["query"].Value);

        if (parameters.Count > 0)
        {
            var longest = Math.Min(parameters.Max(parameter => parameter.Name.Length), 30);
            result += (result.Length > 0 ? "\n\n" : "") + string.Join('\n', parameters.Select(parameter =>
                parameter.Value is null ? parameter.Name : $"{parameter.Name.PadRight(longest)} = {parameter.Value}"));
        }

        return new(result)
        {
            Note = parameters.Count switch
            {
                0 => null,
                1 => "1 parameter",
                var count => string.Create(CultureInfo.InvariantCulture, $"{count:N0} parameters"),
            },
        };

        void Add(string name, string value)
        {
            if (value.Length > 0)
            {
                lines.Add((name, value));
            }
        }
    }

    [GeneratedRegex(@"\A(?:[a-z][a-z0-9+.-]*:(?=//|[^0-9])|//)", RegexOptions.IgnoreCase)]
    private static partial Regex Scheme();

    /// <summary>A name with a dot, or localhost, at the start.</summary>
    [GeneratedRegex(@"\A(?:localhost|[\w-]+(?:\.[\w-]+)+)(?=[:/?#]|\z)", RegexOptions.IgnoreCase)]
    private static partial Regex WithServer();

    private static List<(string Name, string? Value)> Parameters(string query) =>
        [.. query.Split('&', StringSplitOptions.RemoveEmptyEntries).Select(parameter =>
        {
            var equals = parameter.IndexOf('=');

            // Here a plus is a space, which the rest of an address doesn't have.
            return equals < 0
                ? (Decode(parameter.Replace('+', ' ')), (string?)null)
                : (Decode(parameter[..equals].Replace('+', ' ')), Decode(parameter[(equals + 1)..].Replace('+', ' ')));
        })];

    /// <summary>What can't be decoded is shown as it is, because it is only one part of many.</summary>
    private static string Decode(string part)
    {
        if (!part.Contains('%'))
        {
            return part;
        }

        try
        {
            return UrlDecoder.Decode(part).Text.ReplaceLineEndings("\n").Replace("\n", "\n    ");
        }
        catch (UrlMistake)
        {
            return part;
        }
    }

    /// <summary>A host with other letters is sent in a form such as xn--caf-dma.example.</summary>
    private static string Host(string host)
    {
        if (host.StartsWith('['))
        {
            return host;
        }

        host = Decode(host).ToLowerInvariant();

        try
        {
            var names = new IdnMapping();
            var (shown, sent) = (names.GetUnicode(host), names.GetAscii(host));
            return shown == sent ? host : $"{shown}, sent as {sent}";
        }
        catch (ArgumentException)
        {
            return host;
        }
    }
}
