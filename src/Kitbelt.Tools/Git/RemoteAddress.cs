namespace Kitbelt.Tools.Git;

/// <summary>Turns the address that Git uses for a server into the one of its web page.</summary>
internal static class RemoteAddress
{
    /// <returns>Null when there is none, such as for a folder on this PC. A name or password in the address is left out.</returns>
    public static string? ToWeb(string address)
    {
        address = address.Trim();

        // Such as git@github.com:owner/name.git, which is no address in the usual form.
        if (!address.Contains("://", StringComparison.Ordinal))
        {
            var colon = address.IndexOf(':');

            // One letter in front is a drive.
            if (colon < 2 || address.AsSpan(0, colon).ContainsAny('/', '\\'))
            {
                return null;
            }

            address = $"ssh://{address[..colon]}/{address[(colon + 1)..].TrimStart('/')}";
        }

        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("https" or "http" or "ssh" or "git")
            // A name without a dot is mostly a short one from the settings of SSH.
            || !(uri.Host.Contains('.') || uri.Host == "localhost"))
        {
            return null;
        }

        var isWeb = uri.Scheme is "https" or "http";
        var path = uri.AbsolutePath.TrimEnd('/');

        if (path.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            path = path[..^4];
        }

        // Azure has other paths for SSH than for the web.
        if (path.Length < 2 || uri.Host.Equals("ssh.dev.azure.com", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var host = uri.Host.Equals("ssh.github.com", StringComparison.OrdinalIgnoreCase) ? "github.com" : uri.Host;
        var port = isWeb && !uri.IsDefaultPort ? $":{uri.Port}" : "";

        return $"{(uri.Scheme == "http" ? "http" : "https")}://{host}{port}{path}";
    }
}
