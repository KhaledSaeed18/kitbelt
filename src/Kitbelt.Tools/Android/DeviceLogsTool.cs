using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Android;

/// <summary>Shows what the apps on a device write into its log, as it happens.</summary>
public static partial class DeviceLogsTool
{
    private const string From = "from";
    private const string InFront = "The app in front";
    private const string Everything = "All apps";
    private const string Level = "level";
    private const string AllLevels = "Everything";
    private const string Warnings = "Warnings and errors";
    private const string Errors = "Only errors";

    // More than anybody reads. The search looks at all that is kept.
    private const int MostRows = 200;

    private static readonly ConcurrentDictionary<string, LogReader> Readers = [];

    public static ListTool Tool { get; } = new()
    {
        Id = "device-logs",
        Name = "Device logs",
        Description = "Live logs with filters for each app",
        Group = ToolGroups.Web,
        Section = "Mobile",
        Icon = "\uE9D9",
        OtherWords = ["logcat", "android log", "crash log"],
        SearchHint = "Search by text or tag",
        IsOnlyForApp = true,
        Options = [new(From, "From", InFront, Everything), new(Level, "Show", AllLevels, Warnings, Errors)],
        Answer = (typed, options, _) => Adb.Find() is { } adb ? List(adb, typed, options, Follow) : new([], Adb.Missing),
    };

    private static LogReader Follow(string serial)
    {
        if (Readers.TryGetValue(serial, out var reader) && !reader.IsOver)
        {
            return reader;
        }

        return Readers[serial] = new(serial);
    }

    internal static ListAnswer List(Adb adb, string typed, IReadOnlyDictionary<string, string> options, Func<string, LogReader> follow)
    {
        var devices = adb.Devices().Where(device => device.IsReady).ToArray();

        if (devices.Length == 0)
        {
            return new([], "No device is ready. Connect a phone with USB debugging, or start an emulator.");
        }

        var levels = options[Level] switch { Errors => "EF", Warnings => "WEF", _ => "VDIWEF" };
        var words = typed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var sections = devices.Select(device =>
        {
            var app = options[From] == InFront ? AppInFront(adb, device) : null;
            var entries = follow(device.Serial).Read()
                .Where(entry => (app is null || app.Processes.Contains(entry.Process))
                    && levels.Contains(entry.Level)
                    && words.All(word => entry.Text.Contains(word, StringComparison.CurrentCultureIgnoreCase) || entry.Tag.Contains(word, StringComparison.CurrentCultureIgnoreCase)))
                .Take(MostRows);

            return new ListSection(device.Serial, app?.Name ?? device.Name, [.. entries.Select(entry => Row(device, entry))]) { Note = $"On {device.Name}, the newest first" };
        });

        return new(
            [.. sections.Where(section => section.Rows.Count > 0)],
            typed.Trim().Length > 0 ? $"Nothing found for \"{typed}\"." : "Nothing yet. What the app writes shows up here by itself.");
    }

    private static ListRow Row(AndroidDevice device, LogEntry entry)
    {
        var end = entry.Text.IndexOf('\n');

        return new($"{device.Serial} {entry.Number}", end < 0 ? entry.Text : entry.Text[..end])
        {
            Mark = entry.Level switch { 'F' => "crash", 'E' => "error", 'W' => "warning", _ => null },
            Detail = entry.Tag + (end < 0 ? "" : $"   {string.Join(' ', entry.Text[(end + 1)..Math.Min(entry.Text.Length, end + 400)].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))}"),
            Value = entry.Time[..8],
            Main = new CopyAction("Copy", entry.Text),
            More = [new CopyAction("Copy with time and tag", $"{entry.Time} {entry.Level} {entry.Tag}: {entry.Text}")],
        };
    }

    /// <returns>The app that the user sees on the device, or null when Android doesn't say.</returns>
    private static FrontApp? AppInFront(Adb adb, AndroidDevice device)
    {
        // Asked together, because each question takes a moment.
        var text = adb.On(device, "shell", "dumpsys activity activities | grep -m1 -E 'ResumedActivity'; ps -A -o PID,NAME").Text;

        if (Resumed().Match(text) is not { Success: true } found)
        {
            return null;
        }

        var name = found.Groups[1].Value;
        return new(name, ProcessesOf(name, text));
    }

    /// <summary>An app can have more than one, such as "com.shop:sync".</summary>
    internal static IReadOnlySet<int> ProcessesOf(string app, string text) =>
        Process().Matches(text)
            .Where(line => line.Groups[2].Value is var name && (name == app || name.StartsWith(app + ":", StringComparison.Ordinal)))
            .Select(line => int.Parse(line.Groups[1].Value, CultureInfo.InvariantCulture))
            .ToHashSet();

    [GeneratedRegex(@"ResumedActivity.*?\s([A-Za-z][\w.]*)/")]
    private static partial Regex Resumed();

    [GeneratedRegex(@"^\s*(\d+)\s+(\S+)\s*$", RegexOptions.Multiline)]
    private static partial Regex Process();

    private sealed record FrontApp(string Name, IReadOnlySet<int> Processes);
}
