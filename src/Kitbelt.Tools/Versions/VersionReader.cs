using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using Kitbelt.Core;

namespace Kitbelt.Tools.Versions;

/// <summary>Starts a program to ask for its version, and remembers the answer until the file changes.</summary>
internal static class VersionReader
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    // A small file that starts another version, such as those of pyenv, doesn't change when that does.
    private static readonly TimeSpan RememberFor = TimeSpan.FromMinutes(5);

    private static readonly ConcurrentDictionary<string, (DateTime Written, DateTime Asked, string? Version)> Known =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Null when it doesn't answer.</summary>
    public static string? Read(string file, string question)
    {
        var written = File.GetLastWriteTimeUtc(file);

        if (Known.TryGetValue(file, out var known) && known.Written == written && DateTime.UtcNow - known.Asked < RememberFor)
        {
            return known.Version;
        }

        var version = Ask(file, question);
        Known[file] = (written, DateTime.UtcNow, version);
        return version;
    }

    private static string? Ask(string file, string question)
    {
        var start = new ProcessStartInfo(file, question)
        {
            // Some answer for the project they are started in.
            WorkingDirectory = Path.GetTempPath(),
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        // A question about the version is no reason to go online, to install something or to report anything.
        foreach (var (name, value) in new[]
        {
            ("COREPACK_ENABLE_NETWORK", "0"),
            ("RUSTUP_AUTO_INSTALL", "0"),
            ("NO_UPDATE_NOTIFIER", "1"),
            ("GH_NO_UPDATE_NOTIFIER", "1"),
            ("CHECKPOINT_DISABLE", "1"),
            ("PIP_DISABLE_PIP_VERSION_CHECK", "1"),
            ("POWERSHELL_UPDATECHECK", "Off"),
            ("POWERSHELL_TELEMETRY_OPTOUT", "1"),
            ("DOTNET_CLI_TELEMETRY_OPTOUT", "1"),
            ("DOTNET_NOLOGO", "1"),
        })
        {
            start.Environment[name] = value;
        }

        try
        {
            using var process = Process.Start(start)!;
            process.StandardInput.Close();

            // Java answers where others write their problems.
            var output = OwnThread.Run(process.StandardOutput.ReadToEnd);
            var errors = OwnThread.Run(process.StandardError.ReadToEnd);

            if (!Task.WaitAll([output, errors], Patience))
            {
                process.Kill(entireProcessTree: true);
                return null;
            }

            process.WaitForExit();
            return process.ExitCode == 0 ? VersionText.In(output.Result) ?? VersionText.In(errors.Result) : null;
        }
        catch (Win32Exception)
        {
            // It is damaged, or for another kind of processor.
            return null;
        }
    }
}
