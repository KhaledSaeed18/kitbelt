namespace Kitbelt.Tools.Git;

/// <summary>What matters here from the settings of Git and of one repository.</summary>
internal sealed record GitSettings
{
    private readonly Dictionary<string, string> _remoteOf = new(StringComparer.Ordinal);

    /// <summary>The addresses of the servers it knows, by the name of each one.</summary>
    public Dictionary<string, string> Remotes { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Settings that switch off the filters a repository brings along. A filter is a program, and even a look at
    /// what changed would start it. Those that the user set up for all repositories stay.
    /// </summary>
    public IReadOnlyList<(string Name, string Value)> FiltersOff { get; private set; } = [];

    /// <param name="text">From git config --show-scope --null --list.</param>
    public static GitSettings Read(string text)
    {
        var settings = new GitSettings();
        var filters = new SortedSet<string>(StringComparer.Ordinal);
        var parts = text.Split('\0');

        for (var i = 0; i + 1 < parts.Length; i += 2)
        {
            var (scope, entry) = (parts[i], parts[i + 1]);
            var lineEnd = entry.IndexOf('\n');
            var key = lineEnd < 0 ? entry : entry[..lineEnd];
            var value = lineEnd < 0 ? "" : entry[(lineEnd + 1)..];

            // The name in the middle can have dots in it, such as that of a branch.
            var (first, last) = (key.IndexOf('.'), key.LastIndexOf('.'));

            if (first >= last)
            {
                continue;
            }

            var name = key[(first + 1)..last];

            switch (key[..first], key[(last + 1)..])
            {
                case ("filter", _) when scope is not ("system" or "global"):
                    filters.Add(name);
                    break;
                case ("remote", "url"):
                    settings.Remotes.TryAdd(name, value);
                    break;
                case ("branch", "remote"):
                    settings._remoteOf[name] = value;
                    break;
            }
        }

        settings.FiltersOff =
        [
            .. filters.SelectMany(name => ((string, string)[])
                [($"filter.{name}.clean", ""), ($"filter.{name}.process", ""), ($"filter.{name}.required", "false")]),
        ];
        return settings;
    }

    /// <summary>The page of the server a branch belongs to, or else of the usual one.</summary>
    public string? WebPage(string? branch)
    {
        var name = branch is not null && _remoteOf.TryGetValue(branch, out var own) && Remotes.ContainsKey(own) ? own
            : Remotes.ContainsKey("origin") ? "origin"
            : Remotes.Keys.FirstOrDefault();

        return name is null ? null : RemoteAddress.ToWeb(Remotes[name]);
    }
}
