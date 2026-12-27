using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Android;

/// <summary>Opens a link on a device, and says which app takes it.</summary>
public static partial class DeepLinksTool
{
    private const string View = "-a android.intent.action.VIEW -c android.intent.category.BROWSABLE";
    private const int MostRecent = 10;

    // Only in memory, because a link can hold a token.
    private static readonly List<string> Recent = [];

    public static ListTool Tool { get; } = new()
    {
        Id = "deep-links",
        Name = "Deep links",
        Description = "Open and test app links on a device",
        Group = ToolGroups.Web,
        Section = "Mobile",
        Icon = "\uE8A7",
        OtherWords = ["app links", "intent", "url scheme", "test link"],
        SearchHint = "Type a link, such as shop://items/5",
        IsOnlyForApp = true,
        Answer = (typed, _, _) => Adb.Find() is { } adb ? List(adb, typed, Opened()) : new([], Adb.Missing),
    };

    private static IReadOnlyList<string> Opened()
    {
        lock (Recent)
        {
            return [.. Recent];
        }
    }

    internal static ListAnswer List(Adb adb, string typed, IReadOnlyList<string> recent)
    {
        var link = typed.Trim();
        var isLink = Link().IsMatch(link);

        if (link.Length > 0 && !isLink)
        {
            return new([], "This is no link yet. One looks like shop://items/5 or https://shop.example/items/5.");
        }

        var devices = adb.Devices().Where(device => device.IsReady).ToArray();

        if (devices.Length == 0)
        {
            return new([], "No device is ready. Connect a phone with USB debugging, or start an emulator.");
        }

        if (isLink)
        {
            return new([new("devices", "Devices", [.. devices.Select(device => Row(adb, device, link))])], "");
        }

        return new(
            recent.Count == 0 ? [] : [new("recent", "Opened before", [.. recent.SelectMany(one => devices.Select(device => Row(adb, device, one, isRecent: true)))])],
            "Type or paste a link, and open it on a device.");
    }

    private static ListRow Row(Adb adb, AndroidDevice device, string link, bool isRecent = false)
    {
        var app = Resolve(adb.On(device, "shell", $"cmd package resolve-activity --brief {View} -d {Adb.Quote(link)}").Text);

        return new($"{device.Serial} {link}", isRecent ? link : device.Name)
        {
            Mark = app is null ? "no app takes it" : null,
            Detail = (isRecent ? $"On {device.Name}. " : "") + (app switch
            {
                null => "No app on this device has said that it opens such links",
                "android" => "Several apps can open it, so Android asks which one",
                _ => $"Opens in {app}",
            }),
            Main = app is null ? null : new DoAction("Open", () => Open(adb, device, link)),
            More = [new CopyAction("Copy the command", $"adb -s {device.Serial} shell am start {View} -d \"{Adb.Quote(link)}\"")],
        };
    }

    /// <summary>The app that Android would open, or null. The last line is such as "com.shop/.MainActivity".</summary>
    internal static string? Resolve(string text) =>
        text.Split('\n')[^1].Trim() is var last && last.IndexOf('/') is > 0 and var end ? last[..end] : null;

    private static ActionResult Open(Adb adb, AndroidDevice device, string link)
    {
        var result = adb.On(device, "shell", $"am start -W {View} -d {Adb.Quote(link)}");

        if (result.Code != 0 || result.Text.Contains("Error:", StringComparison.Ordinal))
        {
            return new($"It doesn't open. {result.Text.Split('\n').FirstOrDefault(line => line.StartsWith("Error:", StringComparison.Ordinal)) ?? result.Problem}", Worked: false);
        }

        lock (Recent)
        {
            Recent.Remove(link);
            Recent.Insert(0, link);

            if (Recent.Count > MostRecent)
            {
                Recent.RemoveAt(MostRecent);
            }
        }

        return new($"It is open on {device.Name}.", Worked: true);
    }

    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9+.-]*:[^\s]+\z")]
    private static partial Regex Link();
}
