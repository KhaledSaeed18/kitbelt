using System.Globalization;
using System.Net.Sockets;
using System.Security.Cryptography;
using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Hosts;

namespace Kitbelt.Tools.LocalHttps;

/// <summary>Gives the servers on this PC names such as https://shop.test, with a certificate that browsers trust.</summary>
public static class LocalHttpsTool
{
    private const int HttpsPort = 443;

    private static readonly Lock OneAtATime = new();
    private static HttpsDoor? _door;
    private static string? _problem;

    public static ListTool Tool { get; } = new()
    {
        Id = "local-https",
        Name = "Local HTTPS",
        Description = "Names like https://shop.test for your servers",
        Group = ToolGroups.Web,
        Section = "Web",
        Icon = "\uE785",
        OtherWords = ["https", "reverse proxy", "local domain", "self-signed", "tls"],
        SearchHint = "Search by name or port",
        // The names work while the app runs.
        IsOnlyForApp = true,
        New = new("New name", () => Draft("New name", null)),
        Read = _ => List(File(), PortTable.Read(), _problem),
        NothingFound = typed => typed.Length == 0
            ? "No names yet. \"New name\" gives a server on this PC an address such as https://shop.test."
            : $"Nothing found for \"{typed}\".",
    };

    /// <summary>Opens the names that were on, when Kitbelt starts.</summary>
    public static void Resume()
    {
        if (File().Read().Any(site => site.IsOn))
        {
            Arrange();
        }
    }

    internal static IReadOnlyList<ListSection> List(LocalSiteFile file, IReadOnlyList<OpenPort> ports, string? problem)
    {
        var sites = file.Read();

        if (file.Problem is { } mistake)
        {
            return [new("problem", "Can't be read", [new("file", "https.json") { Detail = mistake, Main = new OpenAction("Open file", file.Path) }])];
        }

        return sites.Count == 0 ? [] :
        [
            new("sites", "Names", [.. sites.Select(site => Row(site, ports.Any(port => port.Protocol == PortProtocol.Tcp && port.Number == site.Port)))])
            {
                Note = problem ?? "They work on this PC while Kitbelt runs",
            },
        ];
    }

    private static ListRow Row(LocalSite site, bool isRunning) => new(site.Name, site.Address)
    {
        Mark = site.IsOn ? "on" : "off",
        Detail = $"Leads to port {site.Port}{(isRunning ? "" : ", where nothing runs right now")}",
        Numbers = [site.Port],
        Main = site.IsOn ? new OpenAction("Open", site.Address) : new DoAction("Turn on", () => Switch(site, isOn: true)),
        More =
        [
            .. site.IsOn ? [new DoAction("Turn off", () => Switch(site, isOn: false))] : Array.Empty<RowAction>(),
            new CopyAction("Copy", site.Address),
            new EditAction("Edit", () => Draft($"Edit {site.Name}", site)),
            new DoAction("Delete", () => Delete(site))
            {
                Question = new($"Delete {site.Name}?", $"Its certificate goes too{(site.NeedsHosts ? ", and its entry in the hosts file, for which Windows asks for an administrator" : "")}."),
            },
        ],
    };

    private static TextDraft Draft(string title, LocalSite? before) =>
        new(title, before?.Name ?? "", "Such as shop.test or shop.localhost", before?.Port.ToString(CultureInfo.InvariantCulture) ?? "", (name, port) => Save(name, port, before))
        {
            LineName = "Port of your server",
            TextHint = "3000",
            Done = "It is saved.",
        };

    /// <summary>What was typed as a site, or what is wrong with it.</summary>
    internal static (LocalSite? Site, string? Problem) Read(string typedName, string typedPort)
    {
        var name = typedName.Trim().ToLowerInvariant().Replace("https://", "", StringComparison.Ordinal).TrimEnd('/');

        return name.Length == 0 ? (null, "Type a name, such as shop.test.")
            : !LocalSiteFile.IsName(name) ? (null, "The name has to end with .test or .localhost, such as shop.test. Those two never belong to a real site.")
            : !ushort.TryParse(typedPort.Trim().TrimStart(':'), NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port is 0 or HttpsPort
                ? (null, "Type the port on which your server runs, such as 3000.")
            : (new(name, port, IsOn: true), null);
    }

    private static string? Save(string typedName, string typedPort, LocalSite? before)
    {
        if (Read(typedName, typedPort) is not { Site: { } site } read)
        {
            return Read(typedName, typedPort).Problem;
        }

        if (File().Read().Any(other => other.Name == site.Name && other.Name != before?.Name))
        {
            return $"There is already a site with the name {site.Name}.";
        }

        if ((Prepare(site) ?? File().Replace(before, site)) is { } problem)
        {
            return problem;
        }

        // It is saved now, so what is still in the way shows above the list.
        Arrange();

        if (before is not null && before.Name != site.Name)
        {
            Forget(before.Name);
        }

        return null;
    }

    /// <summary>Whatever the name still needs: a certificate, and an entry in the hosts file.</summary>
    private static string? Prepare(LocalSite site)
    {
        try
        {
            if (SiteCertificates.Find(site.Name) is null && SiteCertificates.Make(site.Name) is { } refused)
            {
                return refused;
            }
        }
        catch (CryptographicException problem)
        {
            return $"There is no certificate. {problem.Message}";
        }

        return site.NeedsHosts && !HostsFile.OfPc.Read().Any(entry => entry.IsOn && Leads(entry, site.Name))
            ? HostsFile.Replace(null, HostsLine(site.Name))
            : null;
    }

    private static string HostsLine(string name) => $"127.0.0.1 {name} # Kitbelt, Local HTTPS";

    private static bool Leads(HostEntry entry, string name) =>
        entry.Address is "127.0.0.1" or "::1" && entry.Names.Split(' ').Contains(name, StringComparer.OrdinalIgnoreCase);

    private static ActionResult Switch(LocalSite site, bool isOn)
    {
        var problem = (isOn ? Prepare(site) : null) ?? File().Replace(site, site with { IsOn = isOn }) ?? Arrange();
        return problem is null ? new($"{site.Address} is {(isOn ? "on" : "off")}.", Worked: true) : new(problem, Worked: false);
    }

    private static ActionResult Delete(LocalSite site)
    {
        if ((File().Replace(site, null) ?? Arrange()) is { } problem)
        {
            return new(problem, Worked: false);
        }

        return Forget(site.Name) is { } left
            ? new($"{site.Name} is deleted, but not its entry in the hosts file. {left}", Worked: false)
            : new($"{site.Name} is deleted.", Worked: true);
    }

    /// <summary>Takes back what <see cref="Prepare"/> did for a name.</summary>
    /// <returns>Why its entry in the hosts file is still there, or null.</returns>
    private static string? Forget(string name)
    {
        try
        {
            SiteCertificates.Remove(name);
        }
        catch (CryptographicException)
        {
            // It is good for nothing but this name.
        }

        // Only the line that was made here. One that the user wrote stays.
        return HostsFile.OfPc.Read().FirstOrDefault(entry => entry.Line == HostsLine(name)) is { } entry ? HostsFile.Replace(entry, null) : null;
    }

    /// <summary>Opens the door for the names that are on, or closes it when there is none.</summary>
    /// <returns>Why it can't be opened, or null.</returns>
    private static string? Arrange()
    {
        lock (OneAtATime)
        {
            var sites = new Dictionary<string, DoorSite>();
            _problem = null;

            foreach (var site in File().Read().Where(site => site.IsOn))
            {
                if (SiteCertificates.Find(site.Name) is { } certificate)
                {
                    sites[site.Name] = new(site.Port, certificate);
                }
                else
                {
                    _problem = $"The certificate of {site.Name} has run out or is gone. Turn it off and on again";
                }
            }

            if (sites.Count == 0)
            {
                _door?.Dispose();
                _door = null;
                return _problem;
            }

            try
            {
                _door ??= new HttpsDoor();
                _door.Sites = sites;
            }
            catch (SocketException)
            {
                _problem = Holder() is { } holder ? $"{holder} uses port {HttpsPort} already. End it, and turn the name on again" : $"Port {HttpsPort} is in use, or Windows keeps it";
            }

            return _problem;
        }
    }

    private static string? Holder() =>
        PortTable.Read().FirstOrDefault(port => port.Protocol == PortProtocol.Tcp && port.Number == HttpsPort) is { } open
        && Programs.Take().Find(open.ProcessId) is { } program ? program.Name : null;

    private static LocalSiteFile File() => new(SettingsFolder.Current);
}
