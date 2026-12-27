using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Kitbelt.Core;

namespace Kitbelt.Tools.HostCheck;

/// <summary>Shows where a name leads, whether its server answers and how fast, and how long its certificate is valid.</summary>
public static class HostCheckTool
{
    public static TextTool Tool { get; } = new()
    {
        Id = "host-check",
        Name = "Host check",
        Description = "DNS, certificate and response time of a host",
        Group = ToolGroups.Web,
        Section = "Web",
        Icon = "\uEC05",
        OtherWords = ["dns", "ping", "domain", "lookup", "ssl expiry", "response time"],
        InputHint = "Type a host or an address, such as example.com",
        RunsWhenAsked = true,
        KeepLines = true,
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        if (Target(input.Text) is not { } target)
        {
            return Problem(string.IsNullOrWhiteSpace(input.Text) ? "Type a host first, such as example.com." : "This isn't a host. One looks like example.com or localhost:3000.");
        }

        var (host, port, isSecure) = target;
        var watch = Stopwatch.StartNew();
        IPAddress[] addresses;
        var isNumber = IPAddress.TryParse(host, out var number);

        try
        {
            addresses = isNumber ? [number!] : Dns.GetHostAddresses(host);
        }
        catch (SocketException)
        {
            return Problem($"There is no host {host}, or no connection to the internet.");
        }

        var lookup = watch.Elapsed;
        var asks = Task.Run(() => !isNumber && host.Contains('.') ? DnsRecords.Of(host) : []);
        var visit = VisitAny(host, addresses, port ?? (isSecure ? 443 : 80), isSecure, input.Stop);

        // Many servers in a network of one's own have no certificate.
        if (port is null && isSecure && visit.Connected == TimeSpan.Zero)
        {
            var plain = VisitAny(host, addresses, 80, isSecure: false, input.Stop);
            visit = plain.Status is null ? visit : plain;
        }

        return new(Describe(host, addresses, lookup, visit, asks.Result, DateTimeOffset.UtcNow))
        {
            Note = visit.Problem is not null ? "No answer" : $"{Milliseconds(lookup + visit.Connected + (visit.Secured ?? default) + (visit.Answered ?? default))} in all",
            IsNo = visit.Problem is not null || visit.Certificate?.Problems.Count > 0,
        };
    }

    /// <summary>The next address when one can't be reached, as browsers do. Many PCs have no IPv6 to the internet.</summary>
    private static HostVisit VisitAny(string host, IPAddress[] addresses, int port, bool isSecure, CancellationToken stop)
    {
        HostVisit? last = null;

        foreach (var address in addresses.OrderBy(address => address.AddressFamily != AddressFamily.InterNetwork).Take(3))
        {
            last = HostChecker.Visit(host, address, port, isSecure, stop);

            if (last.Connected > TimeSpan.Zero || stop.IsCancellationRequested)
            {
                break;
            }
        }

        return last!;
    }

    /// <summary>What to ask, from a host alone or a whole address.</summary>
    internal static (string Host, int? Port, bool IsSecure)? Target(string text)
    {
        var typed = text.Trim();
        var hasScheme = typed.Contains("://", StringComparison.Ordinal);

        if (typed.Length == 0
            || typed.Any(char.IsWhiteSpace)
            || !Uri.TryCreate(hasScheme ? typed : $"https://{typed}", UriKind.Absolute, out var uri)
            || uri.Host.Length == 0)
        {
            return null;
        }

        var host = uri.IdnHost.Trim('[', ']');
        var isHere = uri.IsLoopback || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase);

        // A port on this PC is nearly always a server without a certificate.
        var isSecure = hasScheme ? uri.Scheme is not ("http" or "ws") : !(isHere && !uri.IsDefaultPort);
        return (host, uri.IsDefaultPort ? null : uri.Port, isSecure);
    }

    internal static string Describe(
        string host, IReadOnlyList<IPAddress> addresses, TimeSpan lookup, HostVisit visit, IReadOnlyList<DnsRecord> records, DateTimeOffset now)
    {
        var lines = new List<(string Name, string Value)>
        {
            ("Host", host),
            ("Addresses", string.Join('\n', addresses)),
            ("Answer", visit.Problem is { } problem ? $"Port {visit.Port} {problem}" : visit.Status ?? $"Port {visit.Port} is open, but doesn't speak HTTP"),
        };

        if (visit.Location is { } location)
        {
            lines.Add(("Leads to", location));
        }

        var times = new List<string> { $"name {Milliseconds(lookup)}" };

        if (visit.Connected > TimeSpan.Zero)
        {
            times.Add($"connection {Milliseconds(visit.Connected)}");
        }

        if (visit.Secured is { } secured)
        {
            times.Add($"TLS {Milliseconds(secured)}");
        }

        if (visit.Answered is { } answered)
        {
            times.Add($"answer {Milliseconds(answered)}");
        }

        lines.Add(("Time", string.Join(", ", times)));

        if (visit.Certificate is { } certificate)
        {
            var days = (int)Math.Floor((certificate.Until - now).TotalDays);

            lines.Add(("", ""));
            lines.Add(("Certificate", certificate.Problems.Count == 0 ? "trusted" : $"not trusted: {string.Join(", and ", certificate.Problems)}"));
            lines.Add(("Valid until", string.Create(CultureInfo.InvariantCulture, $"{certificate.Until:yyyy-MM-dd}, {(days >= 0 ? $"{days:N0} days left" : $"{-days:N0} days ago")}")));
            lines.Add(("Signed by", certificate.Issuer));
            lines.Add(("For", string.Join(", ", certificate.Names.Take(6)) + (certificate.Names.Count > 6 ? $" and {certificate.Names.Count - 6} more" : "")));
            lines.Add(("Security", visit.Tls ?? ""));
        }

        if (records.Count > 0)
        {
            lines.Add(("", ""));
            lines.AddRange(records.Select(record => (record.Kind, $"{record.Value}   (for {TimeText(record.Seconds)})")));
        }

        var width = lines.Max(line => line.Name.Length) + 2;
        var text = new StringBuilder();

        foreach (var (name, value) in lines)
        {
            text.Append((name.PadRight(width) + value.Replace("\n", "\n" + new string(' ', width), StringComparison.Ordinal)).TrimEnd()).Append('\n');
        }

        return text.ToString().TrimEnd('\n');
    }

    private static string Milliseconds(TimeSpan time) => string.Create(CultureInfo.InvariantCulture, $"{Math.Ceiling(time.TotalMilliseconds):0} ms");

    private static string TimeText(int seconds) => seconds switch
    {
        < 120 => $"{seconds} s",
        < 7200 => $"{seconds / 60} min",
        _ => $"{seconds / 3600} h",
    };

    private static TextResult Problem(string message) => new("") { Problem = new(message, 0) { IsAboutAll = true } };
}
