using System.Diagnostics;
using System.Text;

namespace Kitbelt.Tools.Own;

internal enum ScriptEnd
{
    /// <summary>It came to its end by itself.</summary>
    Done,
    Stopped,
    TookTooLong,
    WroteTooMuch,
}

internal sealed record ScriptResult(ScriptEnd End, int Code, string Output, string Errors);

/// <summary>Runs a command of the user, as a terminal would, and waits for its end.</summary>
internal static class ScriptRun
{
    private const int MaxOutput = 10 * 1024 * 1024;

    // What a script left running can keep the output open. Nobody waits for that.
    private static readonly TimeSpan LastWords = TimeSpan.FromMilliseconds(500);

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <param name="text">Goes to the standard input. It is never a part of the command, so nothing in it can run.</param>
    /// <param name="limit">Null when it may take as long as it wants.</param>
    public static ScriptResult Run(
        string command, string folder, IReadOnlyDictionary<string, string> variables, string text, TimeSpan? limit, CancellationToken stop)
    {
        var start = new ProcessStartInfo("cmd.exe")
        {
            // Without the first command, PowerShell and others would take the text for one in an old encoding.
            Arguments = $"/d /s /c \"chcp 65001>nul & {WithProgram(command)}\"",
            WorkingDirectory = folder,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        // The same for Python, and no colors, which would show as signs.
        start.Environment["PYTHONUTF8"] = "1";
        start.Environment["NO_COLOR"] = "1";

        // With it, Windows wouldn't find a script in the folder of the tool.
        start.Environment.Remove("NoDefaultCurrentDirectoryInExePath");

        foreach (var (name, value) in variables)
        {
            start.Environment[name] = value;
        }

        using var ending = CancellationTokenSource.CreateLinkedTokenSource(stop);
        using var job = new ScriptJob();
        using var process = Process.Start(start)!;
        job.Add(process);

        var output = new Written(process.StandardOutput.BaseStream, ending.Cancel);
        var errors = new Written(process.StandardError.BaseStream, ending.Cancel);
        var writing = OnOwnThread(() => Write(process.StandardInput.BaseStream, text));

        using var over = new ProcessEnd(process);
        var isEnded = WaitHandle.WaitAny([over, ending.Token.WaitHandle], limit ?? Timeout.InfiniteTimeSpan) != 0;

        if (isEnded)
        {
            job.End();
            process.WaitForExit(LastWords);
        }
        else
        {
            job.LetGo();
        }

        Task.WaitAll([output.Reading, errors.Reading, writing], LastWords);

        var end = output.IsTooMuch || errors.IsTooMuch ? ScriptEnd.WroteTooMuch
            : !isEnded ? ScriptEnd.Done
            : stop.IsCancellationRequested ? ScriptEnd.Stopped
            : ScriptEnd.TookTooLong;

        return new(end, process.HasExited ? process.ExitCode : -1, output.Text, errors.Text);
    }

    /// <summary>A script alone gets its program. Windows would open some of them in an editor, or with an old one.</summary>
    internal static string WithProgram(string command)
    {
        var end = command.StartsWith('"') ? command.IndexOf('"', 1) + 1 : command.IndexOf(' ');
        var first = (end <= 0 ? command : command[..end]).Trim('"');

        return Path.GetExtension(first).ToLowerInvariant() switch
        {
            ".js" or ".mjs" or ".cjs" => $"node {command}",
            ".py" => $"python {command}",
            ".ps1" => $"powershell -NoProfile -ExecutionPolicy Bypass -File {command}",
            _ => command,
        };
    }

    /// <summary>
    /// Starts at once. The shared threads can all be busy, and then a script would be over before anyone reads
    /// what it wrote.
    /// </summary>
    private static Task OnOwnThread(Action work) =>
        Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    private static void Write(Stream input, string text)
    {
        try
        {
            using (input)
            {
                input.Write(Utf8.GetBytes(text));
            }
        }
        catch (IOException)
        {
            // Not every script reads its input to the end, or at all.
        }
    }

    /// <summary>Lets a thread wait for the end of a program or for something else, whichever comes first.</summary>
    private sealed class ProcessEnd : WaitHandle
    {
        public ProcessEnd(Process process) => SafeWaitHandle = new(process.Handle, ownsHandle: false);
    }

    /// <summary>Collects what a script writes, up to a limit.</summary>
    private sealed class Written
    {
        private readonly MemoryStream _bytes = new();
        private readonly Lock _lock = new();

        public Written(Stream stream, Action tooMuch) => Reading = OnOwnThread(() => Read(stream, tooMuch));

        public Task Reading { get; }

        public bool IsTooMuch { get; private set; }

        public string Text
        {
            get
            {
                lock (_lock)
                {
                    return Utf8.GetString(_bytes.GetBuffer(), 0, (int)_bytes.Length).TrimStart('\uFEFF');
                }
            }
        }

        private void Read(Stream stream, Action tooMuch)
        {
            var part = new byte[64 * 1024];

            try
            {
                while (stream.Read(part) is > 0 and var count)
                {
                    lock (_lock)
                    {
                        _bytes.Write(part, 0, count);
                    }

                    if (_bytes.Length > MaxOutput)
                    {
                        IsTooMuch = true;
                        tooMuch();
                        return;
                    }
                }
            }
            catch (Exception problem) when (problem is IOException or ObjectDisposedException)
            {
                // The script was ended.
            }
        }
    }
}
