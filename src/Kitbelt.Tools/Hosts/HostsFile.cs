using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Tools.Admin;

namespace Kitbelt.Tools.Hosts;

/// <param name="Line">All of it, as it is in the file.</param>
/// <param name="Number">Which line it is, from 0.</param>
/// <param name="IsOn">False when it has a # in front, so that Windows skips it.</param>
internal sealed record HostEntry(string Line, int Number, bool IsOn, string Address, string Names, string? Comment)
{
    /// <summary>The same line, switched on or off. All else in it stays.</summary>
    public string Switched => IsOn ? "# " + Line : Line.TrimStart().TrimStart('#').TrimStart();
}

/// <summary>The file in which Windows looks up names before it asks the network. Lines that aren't changed stay byte for byte.</summary>
internal sealed partial class HostsFile(string path)
{
    public const string Change = "hosts";

    // The file has no fixed encoding. This one gives every byte back as it was.
    private static readonly Encoding Bytes = Encoding.Latin1;

    // Windows comes with these two, as an explanation.
    private static readonly string[] Samples = ["rhino.acme.com", "x.acme.com"];

    public static HostsFile OfPc { get; } = new(Path.Combine(Environment.SystemDirectory, @"drivers\etc\hosts"));

    public string FullPath => path;

    public IReadOnlyList<HostEntry> Read() =>
        File.Exists(path) ? [.. Lines(File.ReadAllText(path, Bytes)).Select((line, at) => Parse(line, at)).OfType<HostEntry>()] : [];

    internal static HostEntry? Parse(string line, int number)
    {
        if (Entry().Match(line) is not { Success: true } found || !IPAddress.TryParse(found.Groups["address"].Value, out _))
        {
            return null;
        }

        var names = string.Join(' ', found.Groups["names"].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var comment = found.Groups["comment"].Value.Trim();
        var isOn = !found.Groups["off"].Success;

        return !isOn && (Samples.Contains(names) || names == "localhost")
            ? null
            : new(line, number, isOn, found.Groups["address"].Value, names, comment.Length > 0 ? comment : null);
    }

    /// <summary>Asks for an administrator.</summary>
    /// <param name="entry">What to change, or null to add a line.</param>
    /// <param name="line">The new line, or null to delete it.</param>
    /// <returns>Why it didn't work, or null.</returns>
    public static string? Replace(HostEntry? entry, string? line) => AdminChange.Ask(
        Change, [entry?.Number.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "-", entry?.Line ?? "", line ?? ""]);

    /// <summary>For the Kitbelt that runs as administrator.</summary>
    public static bool ChangeForAll(IReadOnlyList<string> words) =>
        words is [var number, var before, var after]
            ? OfPc.Write(number == "-" ? null : int.Parse(number, System.Globalization.CultureInfo.InvariantCulture), before, after)
            : throw new ArgumentException("Three words are needed.", nameof(words));

    /// <returns>False when the line isn't what the user saw any more.</returns>
    internal bool Write(int? number, string before, string after)
    {
        if (after.Length > 0 && Parse(after, 0) is null)
        {
            throw new ArgumentException("This is no entry for the file.", nameof(after));
        }

        var text = File.Exists(path) ? File.ReadAllText(path, Bytes) : "";
        var ending = text.Contains("\r\n", StringComparison.Ordinal) || !text.Contains('\n') ? "\r\n" : "\n";
        var lines = Lines(text).ToList();

        if (number is { } at)
        {
            if (at < 0 || at >= lines.Count || lines[at] != before)
            {
                return false;
            }

            if (after.Length > 0)
            {
                lines[at] = after;
            }
            else
            {
                lines.RemoveAt(at);
            }
        }
        else
        {
            // Behind the last line with something in it.
            var end = lines.FindLastIndex(line => line.Trim().Length > 0) + 1;
            lines.Insert(end, after);

            if (end == lines.Count - 1)
            {
                lines.Add("");
            }
        }

        File.WriteAllText(path, string.Join(ending, lines), Bytes);
        return true;
    }

    private static string[] Lines(string text) => text.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();

    // Only spaces and tabs in between, because a line break would make a second entry that nobody has seen.
    [GeneratedRegex(@"\A[ \t]*(?<off>#[ \t#]*)?(?<address>[0-9a-fA-F:.]+(%\w+)?)[ \t]+(?<names>[A-Za-z0-9._-]+([ \t]+[A-Za-z0-9._-]+)*)[ \t]*(#(?<comment>[^\r\n]*))?\z")]
    private static partial Regex Entry();
}
