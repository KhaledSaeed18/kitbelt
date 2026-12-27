using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Kitbelt.Core;
using Kitbelt.Tools.Versions;

namespace Kitbelt.Tools.Android;

/// <param name="State">"device" when all is well.</param>
internal sealed record AndroidDevice(string Serial, string State, string Name)
{
    public bool IsReady => State == "device";
}

internal sealed record AdbResult(byte[] Bytes, string Errors, int Code)
{
    public string Text => Encoding.UTF8.GetString(Bytes).ReplaceLineEndings("\n").Trim();

    /// <summary>What went wrong, in the words of adb.</summary>
    public string Problem => (Errors.Trim() is { Length: > 0 } errors ? errors : Text).Split('\n')[^1].Trim();
}

/// <summary>Runs adb of the Android SDK, which talks to phones and emulators.</summary>
internal sealed class Adb(Func<IReadOnlyList<string>, TimeSpan, AdbResult> run)
{
    public const string Missing = "adb isn't installed. It comes with Android Studio and with scrcpy, and Kitbelt finds it in the Android SDK or on the PATH.";

    private static readonly TimeSpan Usual = TimeSpan.FromSeconds(15);

    /// <summary>The installed one, or null.</summary>
    public static Adb? Find() => Program() is { } program ? new((words, limit) => Start(program, words, limit)) : null;

    public static string? Program()
    {
        string?[] folders =
        [
            Environment.GetEnvironmentVariable("ANDROID_HOME"),
            Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Android\Sdk"),
        ];

        return folders.OfType<string>().Where(folder => folder.Length > 0).Select(folder => Path.Combine(folder, @"platform-tools\adb.exe")).FirstOrDefault(File.Exists)
            ?? OnPath("adb");
    }

    public static string? OnPath(string name) => ProgramPlaces.Find(name, ProgramPlaces.PathFolders()).FirstOrDefault();

    public IReadOnlyList<AndroidDevice> Devices() => ReadDevices(run(["devices", "-l"], Usual).Text);

    /// <summary>Runs something for one device.</summary>
    public AdbResult On(AndroidDevice device, params IReadOnlyList<string> words) => run(["-s", device.Serial, .. words], Usual);

    public AdbResult On(AndroidDevice device, TimeSpan limit, params IReadOnlyList<string> words) => run(["-s", device.Serial, .. words], limit);

    public AdbResult Run(params IReadOnlyList<string> words) => run(words, Usual);

    /// <summary>For the shell of the device, which would read some signs in it.</summary>
    public static string Quote(string word) => $"'{word.Replace("'", "'\\''", StringComparison.Ordinal)}'";

    internal static IReadOnlyList<AndroidDevice> ReadDevices(string text) =>
    [
        .. text.Split('\n').Skip(1)
            .Select(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Where(words => words.Length >= 2 && words[0] != "*")
            .Select(words => new AndroidDevice(
                words[0],
                words[1],
                words.FirstOrDefault(word => word.StartsWith("model:", StringComparison.Ordinal))?[6..].Replace('_', ' ') ?? words[0])),
    ];

    /// <summary>A program without a window. What it writes can also be a picture.</summary>
    internal static ProcessStartInfo Silent(string program, IReadOnlyList<string> words) => new(program, words)
    {
        CreateNoWindow = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        StandardOutputEncoding = Encoding.UTF8,
    };

    private static AdbResult Start(string program, IReadOnlyList<string> words, TimeSpan limit)
    {
        try
        {
            using var process = Process.Start(Silent(program, words))!;
            using var output = new MemoryStream();
            var reading = OwnThread.Run(() => process.StandardOutput.BaseStream.CopyTo(output));
            var errors = OwnThread.Run(process.StandardError.ReadToEnd);

            if (!process.WaitForExit(limit))
            {
                process.Kill();
                return new([], "The device doesn't answer.", -1);
            }

            // The first adb starts a second one that stays, and that keeps the output open.
            Task.WaitAll([reading, errors], TimeSpan.FromSeconds(1));
            return new(reading.IsCompleted ? output.ToArray() : Kept(output), errors.IsCompletedSuccessfully ? errors.Result : "", process.ExitCode);
        }
        catch (Win32Exception problem)
        {
            return new([], $"adb can't be started. {problem.Message}", -1);
        }
    }

    private static byte[] Kept(MemoryStream output) => output.GetBuffer()[..(int)output.Length];
}
