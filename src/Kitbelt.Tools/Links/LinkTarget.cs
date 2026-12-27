namespace Kitbelt.Tools.Links;

/// <summary>What a link can open.</summary>
internal static class LinkTarget
{
    /// <summary>
    /// What was typed, in the form that Windows opens: an address with its beginning, or a full path without quotes.
    /// </summary>
    /// <returns>Null when it is neither.</returns>
    public static string? Read(string typed)
    {
        var text = typed.Trim().Trim('"').Trim();

        if (Path.IsPathFullyQualified(text))
        {
            return text.IndexOfAny(Path.GetInvalidPathChars()) < 0 ? text : null;
        }

        if (text.Length == 0 || text.Any(char.IsWhiteSpace))
        {
            return null;
        }

        // localhost:3000 looks like an address that starts with "localhost:".
        if (Uri.TryCreate(text, UriKind.Absolute, out var address) && !IsHostWithPort(text))
        {
            return address.Scheme is "http" or "https" && address.Host.Length == 0 || address.Scheme == "javascript" ? null : text;
        }

        var host = text.Split('/', '?', '#', ':')[0];
        var isHost = host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || (host.Contains('.') && Uri.CheckHostName(host) != UriHostNameType.Unknown);

        return !isHost ? null
            : IsLocal(host) ? $"http://{text}"
            : $"https://{text}";
    }

    private static bool IsHostWithPort(string text) =>
        text.Split(':') is [var host, var rest, ..]
        && (host.Contains('.') || host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        && rest.Length > 0 && char.IsAsciiDigit(rest[0]);

    /// <summary>A server on this PC or in the same network rarely has a certificate.</summary>
    private static bool IsLocal(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || Uri.CheckHostName(host) == UriHostNameType.IPv4;
}
