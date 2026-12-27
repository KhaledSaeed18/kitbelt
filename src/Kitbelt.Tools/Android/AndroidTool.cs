using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Android;

/// <summary>Shows the phones and emulators, and does with them what usually needs a long command.</summary>
public static partial class AndroidTool
{
    private const string RecordingFile = "/sdcard/kitbelt-recording.mp4";

    private static readonly TimeSpan InstallLimit = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan PullLimit = TimeSpan.FromMinutes(2);

    // Asked once for each device, because it doesn't change.
    private static readonly ConcurrentDictionary<string, string> Versions = [];
    private static readonly ConcurrentDictionary<string, Process> Recordings = [];

    public static ListTool Tool { get; } = new()
    {
        Id = "android",
        Name = "Android devices",
        Description = "Install apps, take screenshots, mirror",
        Group = ToolGroups.Web,
        Section = "Mobile",
        Icon = "\uE8EA",
        OtherWords = ["adb", "apk", "scrcpy", "phone", "emulator", "install app"],
        SearchHint = "Search, or drop an .apk file here to install it",
        TakesFiles = true,
        IsOnlyForApp = true,
        New = new("Connect over Wi-Fi", ConnectDraft),
        Answer = (typed, _, _) => Adb.Find() is { } adb ? List(adb, typed, Adb.OnPath("scrcpy")) : new([], Adb.Missing),
    };

    internal static ListAnswer List(Adb adb, string typed, string? scrcpy)
    {
        var devices = adb.Devices();
        var package = Package(typed);

        if (devices.Count == 0)
        {
            return new([], "No device is connected. On the phone, turn on USB debugging in the developer options, and connect it with a cable. An emulator shows up by itself.");
        }

        if (package is not null)
        {
            return new([new("install", $"Install {package.Name}", [.. devices.Where(device => device.IsReady).Select(device => InstallRow(adb, device, package))])], "No device is ready.");
        }

        var rows = devices.Select(device => (Device: device, Rows: Rows(adb, device, scrcpy)))
            .Where(one => one.Rows.Any(row => Fits(row, typed)))
            .Select(one => new ListSection(one.Device.Serial, one.Device.Name, one.Rows));

        return new([.. rows], $"Nothing found for \"{typed}\".");
    }

    private static bool Fits(ListRow row, string typed) =>
        $"{row.Name} {row.Detail} {row.Mark}".Contains(typed.Trim(), StringComparison.CurrentCultureIgnoreCase);

    private static FileInfo? Package(string typed) =>
        TypedFile.In(typed) is { } file && file.Extension.Equals(".apk", StringComparison.OrdinalIgnoreCase) ? file : null;

    private static ListRow InstallRow(Adb adb, AndroidDevice device, FileInfo package) => new(device.Serial, device.Name)
    {
        Detail = device.Serial,
        Main = new DoAction("Install", () => Install(adb, device, package)),
    };

    private static ListRow[] Rows(Adb adb, AndroidDevice device, string? scrcpy)
    {
        if (!device.IsReady)
        {
            return
            [
                new(device.Serial, device.Name)
                {
                    Mark = device.State == "unauthorized" ? "not allowed yet" : device.State,
                    Detail = device.State == "unauthorized" ? "Unlock the phone and allow USB debugging for this PC" : "Unplug it and connect it again",
                },
            ];
        }

        var version = Versions.GetOrAdd(device.Serial, _ =>
            adb.On(device, "shell", "getprop ro.build.version.release; getprop ro.build.version.sdk").Text.Split('\n') is [var release, var level]
                ? $"Android {release.Trim()}, API {level.Trim()}" : "Android");
        var isRecording = Recordings.ContainsKey(device.Serial);

        return
        [
            new(device.Serial, version)
            {
                Mark = isRecording ? "recording" : null,
                Detail = device.Serial,
                Main = isRecording ? new DoAction("Stop recording", () => StopRecording(adb, device)) : new DoAction("Screenshot", () => Screenshot(adb, device)),
                More =
                [
                    .. isRecording ? Array.Empty<RowAction>() : [new DoAction("Record the screen", () => Record(device))],
                    .. scrcpy is null ? Array.Empty<RowAction>() : [new DoAction("Mirror the screen", () => Mirror(scrcpy, device))],
                    new EditAction("Install an app", () => InstallDraft(adb, device)),
                    new EditAction("Let it reach a port of this PC", () => PortDraft(adb, device)),
                    new CopyAction("Copy its serial number", device.Serial),
                ],
            },
            .. Ports(adb.On(device, "reverse", "--list").Text).Select(port => new ListRow($"{device.Serial} {port.There}", $"localhost:{port.There}")
            {
                Detail = $"On the device, it leads to port {port.Here} of this PC",
                Numbers = [port.Here],
                Main = new DoAction("Remove", () => Result(adb.On(device, "reverse", "--remove", $"tcp:{port.There}"), $"localhost:{port.There} on the device leads nowhere now.")),
            }),
        ];
    }

    internal static IReadOnlyList<(int There, int Here)> Ports(string text) =>
        [.. PortLine().Matches(text).Select(line => (int.Parse(line.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(line.Groups[2].Value, CultureInfo.InvariantCulture)))];

    [GeneratedRegex(@"tcp:(\d{1,5}) tcp:(\d{1,5})")]
    private static partial Regex PortLine();

    private static ActionResult Install(Adb adb, AndroidDevice device, FileInfo package)
    {
        // A newer version keeps the data of the one before.
        var result = adb.On(device, InstallLimit, "install", "-r", package.FullName);
        return Result(result, $"{package.Name} is on {device.Name}.");
    }

    private static TextDraft InstallDraft(Adb adb, AndroidDevice device) =>
        new($"Install an app on {device.Name}", "", "", "", (_, typed) => Package(typed) is not { } package
            ? "Type the full path of an .apk file. You can also drop the file on this page."
            : Install(adb, device, package) is { Worked: false } problem ? problem.Message : null)
        {
            CanBeNamed = false,
            LineName = "File",
            TextHint = @"C:\code\shop\app-debug.apk",
            SaveName = "Install",
            Done = $"The app is on {device.Name}.",
        };

    private static TextDraft PortDraft(Adb adb, AndroidDevice device) =>
        new("Let it reach a port of this PC", "", "", "", (_, typed) =>
        {
            if (!ushort.TryParse(typed.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port == 0)
            {
                return "Type the port of your server, such as 3000.";
            }

            var result = adb.On(device, "reverse", $"tcp:{port}", $"tcp:{port}");
            return result.Code == 0 ? null : result.Problem;
        })
        {
            CanBeNamed = false,
            LineName = "Port",
            TextHint = "3000",
            SaveName = "Connect",
            Done = "localhost with this port on the device leads to your PC now, until it is unplugged.",
        };

    private static TextDraft ConnectDraft() =>
        new("Connect over Wi-Fi", "", "Such as 192.168.1.20:37123", "", (address, code) => Adb.Find() is { } adb ? Connect(adb, address, code) : Adb.Missing)
        {
            NameTitle = "Address and port, from Wireless debugging on the phone",
            LineName = "Pairing code, only the first time",
            TextHint = "With a code, use the address that shows next to it",
            SaveName = "Connect",
            Done = "It is done. After pairing, connect once more, with the address on the first page of Wireless debugging and no code.",
        };

    internal static string? Connect(Adb adb, string typedAddress, string typedCode)
    {
        var address = typedAddress.Trim();
        var code = typedCode.Trim();

        if (!Address().IsMatch(address))
        {
            return "Type the address with its port, such as 192.168.1.20:37123.";
        }

        if (code.Length > 0 && !code.All(char.IsAsciiDigit))
        {
            return "The pairing code has only digits.";
        }

        // adb says that it worked in its text, and not always in its number.
        var result = code.Length > 0 ? adb.Run("pair", address, code) : adb.Run("connect", address);
        var worked = result.Text.StartsWith(code.Length > 0 ? "Successfully" : "connected", StringComparison.Ordinal)
            || result.Text.StartsWith("already connected", StringComparison.Ordinal);
        return worked ? null : result.Problem;
    }

    [GeneratedRegex(@"\A([A-Za-z0-9][A-Za-z0-9.-]*|\[[0-9a-fA-F:]+\]):\d{1,5}\z")]
    private static partial Regex Address();

    private static ActionResult Screenshot(Adb adb, AndroidDevice device)
    {
        var picture = adb.On(device, "exec-out", "screencap", "-p");

        return picture.Bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G'])
            ? Keep(Environment.SpecialFolder.MyPictures, device, ".png", path => File.WriteAllBytes(path, picture.Bytes))
            : new($"There is no picture. {picture.Problem}", Worked: false);
    }

    private static ActionResult Record(AndroidDevice device)
    {
        try
        {
            var process = Process.Start(new ProcessStartInfo(Adb.Program()!, ["-s", device.Serial, "shell", "screenrecord", RecordingFile]) { CreateNoWindow = true })!;
            Recordings[device.Serial] = process;
            return new("It records until you stop it, for up to 3 minutes. That is the limit of Android.", Worked: true);
        }
        catch (Win32Exception problem)
        {
            return new($"It can't record. {problem.Message}", Worked: false);
        }
    }

    private static ActionResult StopRecording(Adb adb, AndroidDevice device)
    {
        if (!Recordings.TryRemove(device.Serial, out var process))
        {
            return new("It isn't recording any more.", Worked: false);
        }

        using (process)
        {
            // Asked to end, it writes the end of the file, without which nothing can play it.
            adb.On(device, "shell", "pkill -2 screenrecord");
            process.WaitForExit(TimeSpan.FromSeconds(5));
        }

        var problem = "";
        var kept = Keep(Environment.SpecialFolder.MyVideos, device, ".mp4", path =>
        {
            var result = adb.On(device, PullLimit, "pull", RecordingFile, path);
            problem = result.Code == 0 ? "" : result.Problem;
        });

        adb.On(device, "shell", $"rm -f {RecordingFile}");
        return problem.Length == 0 ? kept : new($"There is no recording. {problem}", Worked: false);
    }

    private static ActionResult Keep(Environment.SpecialFolder place, AndroidDevice device, string ending, Action<string> write)
    {
        var name = string.Concat(device.Name.Select(letter => Path.GetInvalidFileNameChars().Contains(letter) ? '-' : letter));
        var path = Path.Combine(Environment.GetFolderPath(place), string.Create(CultureInfo.InvariantCulture, $"{name} {DateTime.Now:yyyy-MM-dd HH.mm.ss}{ending}"));

        try
        {
            write(path);
            return new($"It is in {Path.GetDirectoryName(path)}.", Worked: true)
            {
                Next = new("Open", () =>
                {
                    using var opened = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                    return new("It is open.", Worked: true);
                }),
            };
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return new($"It can't be saved. {problem.Message}", Worked: false);
        }
    }

    private static ActionResult Mirror(string scrcpy, AndroidDevice device)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(scrcpy, ["-s", device.Serial]) { CreateNoWindow = true });
            return new($"The screen of {device.Name} opens in a window of scrcpy.", Worked: true);
        }
        catch (Win32Exception problem)
        {
            return new($"scrcpy can't be started. {problem.Message}", Worked: false);
        }
    }

    private static ActionResult Result(AdbResult result, string done) => result.Code == 0 ? new(done, Worked: true) : new(result.Problem, Worked: false);
}
