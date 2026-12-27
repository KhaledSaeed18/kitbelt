using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.LocalHttps;

/// <summary>A name with https:// that leads to a server on this PC.</summary>
internal sealed record LocalSite(string Name, int Port, bool IsOn)
{
    /// <summary>Browsers know by themselves that these lead to this PC. For the others, it has to be in the hosts file.</summary>
    [JsonIgnore]
    public bool NeedsHosts => !Name.EndsWith(".localhost", StringComparison.Ordinal);

    [JsonIgnore]
    public string Address => $"https://{Name}";
}

/// <summary>What is in https.json.</summary>
internal sealed record LocalSites
{
    public IReadOnlyList<LocalSite> Sites { get; init; } = [];
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, WriteIndented = true)]
[JsonSerializable(typeof(LocalSites))]
internal sealed partial class LocalSitesJson : JsonSerializerContext;

/// <summary>Keeps the sites in the folder with the settings.</summary>
internal sealed partial class LocalSiteFile(string folder)
{
    private static readonly Lock OneAtATime = new();

    private readonly JsonFile<LocalSites> _file = new(System.IO.Path.Combine(folder, "https.json"), LocalSitesJson.Default.LocalSites);

    public string Path => _file.Path;

    /// <summary>What is wrong with the file, or null.</summary>
    public string? Problem { get; private set; }

    /// <summary>By name. What nobody could have saved here is left out, because a certificate is made for each name.</summary>
    public IReadOnlyList<LocalSite> Read()
    {
        lock (OneAtATime)
        {
            _file.Load();
            Problem = _file.Problem;

            return
            [
                .. (_file.Value.Sites ?? []).Where(site => site is not null && IsName(site.Name) && site.Port is > 0 and <= ushort.MaxValue)
                    .DistinctBy(site => site.Name).OrderBy(site => site.Name, StringComparer.Ordinal),
            ];
        }
    }

    /// <param name="before">What it replaces, or null.</param>
    /// <param name="after">What to keep, or null to delete.</param>
    /// <returns>Why that isn't possible, or null.</returns>
    public string? Replace(LocalSite? before, LocalSite? after)
    {
        lock (OneAtATime)
        {
            var others = Read().Where(site => site.Name != before?.Name).ToList();

            if (Problem is not null)
            {
                return $"https.json can't be read. {Problem}";
            }

            if (after is not null)
            {
                if (others.Exists(site => site.Name == after.Name))
                {
                    return $"There is already a site with the name {after.Name}.";
                }

                others.Add(after);
            }

            _file.Save(new() { Sites = [.. others.OrderBy(site => site.Name, StringComparer.Ordinal)] });
            return _file.Problem is { } mistake ? $"This can't be saved. {mistake}" : null;
        }
    }

    /// <summary>
    /// Only the two endings that are set aside for tests, by https://www.rfc-editor.org/rfc/rfc2606. So a certificate from here
    /// can never be used for a real site.
    /// </summary>
    public static bool IsName(string? name) => name is { Length: <= 200 } && Allowed().IsMatch(name);

    [GeneratedRegex(@"\A([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+(test|localhost)\z")]
    private static partial Regex Allowed();
}
