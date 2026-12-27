using System.Net;
using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.Admin;

namespace Kitbelt.Tools.Hosts;

/// <summary>Shows the entries of the hosts file, and switches them on and off.</summary>
public static partial class HostsTool
{
    public static ListTool Tool { get; } = new()
    {
        Id = "hosts",
        Name = "Hosts file",
        Description = "Edit entries and switch them on or off",
        Group = ToolGroups.System,
        Icon = "\uE968",
        OtherWords = ["etc hosts", "block site", "redirect domain"],
        SearchHint = "Search by name or address",
        New = new("New entry", () => Draft("New entry", null)),
        Read = _ => List(HostsFile.OfPc.Read()),
        NothingFound = typed => typed.Length == 0
            ? "The hosts file has no entries. With one, a name such as shop.test leads to the address you choose, on this PC only."
            : $"No entry found for \"{typed}\".",
    };

    internal static IReadOnlyList<ListSection> List(IReadOnlyList<HostEntry> entries)
    {
        ListSection[] sections =
        [
            new("on", "On", [.. entries.Where(entry => entry.IsOn).Select(Row)]) { Note = "A change needs an administrator" },
            new("off", "Off", [.. entries.Where(entry => !entry.IsOn).Select(Row)]),
        ];

        return [.. sections.Where(section => section.Rows.Count > 0)];
    }

    private static ListRow Row(HostEntry entry) => new($"{entry.Number} {entry.Line}", entry.Names)
    {
        Mark = entry.Address,
        Detail = entry.Comment,
        Main = entry.IsOn
            ? new DoAction("Turn off", () => Switch(entry, "is off."))
            : new DoAction("Turn on", () => Switch(entry, "is on. A browser that is open may need a restart to notice.")),
        More =
        [
            new EditAction("Edit", () => Draft("Edit entry", entry)),
            new CopyAction("Copy", $"{entry.Address} {entry.Names}"),
            new OpenAction("Open the hosts file", HostsFile.OfPc.FullPath),
            new DoAction("Delete", () => AdminChange.Result(
                HostsFile.Replace(entry, null),
                $"{entry.Names} is deleted.",
                new("Undo", () => AdminChange.Result(HostsFile.Replace(null, entry.Line), $"{entry.Names} is back.")))),
        ],
    };

    private static ActionResult Switch(HostEntry entry, string done) =>
        AdminChange.Result(HostsFile.Replace(entry, entry.Switched), $"{entry.Names} {done}");

    private static TextDraft Draft(string title, HostEntry? before) =>
        new(title, before?.Names ?? "", "Such as shop.test", before?.Address ?? "127.0.0.1", (names, address) =>
            Line(names, address, before) is var (line, problem) && line is null ? problem : HostsFile.Replace(before, line))
        {
            LineName = "Address",
        };

    /// <summary>The line for the file, or what is wrong.</summary>
    internal static (string? Line, string? Problem) Line(string names, string address, HostEntry? before)
    {
        var all = names.Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries);
        var target = address.Trim();

        if (all.Length == 0)
        {
            return (null, "Type a name, such as shop.test.");
        }

        if (all.FirstOrDefault(name => !HostName().IsMatch(name)) is { } wrong)
        {
            return (null, $"{wrong} is no name of a host. It is only the part after https://, without a path or a port.");
        }

        // 1 alone would be an address for Windows too, but surely not what is meant.
        if (!IPAddress.TryParse(target, out _) || !target.AsSpan().ContainsAny('.', ':') || target.StartsWith('['))
        {
            return (null, "Type the address of a computer, such as 127.0.0.1 for this one.");
        }

        return ($"{(before is { IsOn: false } ? "# " : "")}{target} {string.Join(' ', all)}{(before?.Comment is { } comment ? $" # {comment}" : "")}", null);
    }

    [GeneratedRegex(@"^(?=.{1,253}$)[A-Za-z0-9_]([A-Za-z0-9_-]{0,62})(\.[A-Za-z0-9_][A-Za-z0-9_-]{0,62})*$")]
    private static partial Regex HostName();
}
