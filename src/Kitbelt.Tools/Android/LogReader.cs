using System.ComponentModel;
using System.Diagnostics;
using Kitbelt.Core;

namespace Kitbelt.Tools.Android;

/// <summary>Follows the log of a device while somebody looks at it, and keeps the last messages.</summary>
internal sealed class LogReader : IDisposable
{
    private const int MostKept = 5000;

    // The page asks every few seconds. When it doesn't any more, it is closed.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly Lock _lock = new();
    private readonly LinkedList<LogEntry> _entries = [];
    private readonly Process? _process;
    private readonly Timer? _timer;
    private DateTime _asked = DateTime.UtcNow;
    private long _number;

    /// <param name="serial">The device, or null for a test that writes the lines itself.</param>
    public LogReader(string? serial)
    {
        if (serial is null || Adb.Program() is not { } program)
        {
            return;
        }

        try
        {
            _process = Process.Start(Adb.Silent(program, ["-s", serial, "logcat", "-v", "threadtime", "-T", "500"]))!;
        }
        catch (Win32Exception)
        {
            return;
        }

        OwnThread.Run(() =>
        {
            while (_process.StandardOutput.ReadLine() is { } line)
            {
                Take(line);
            }
        });
        OwnThread.Run(_process.StandardError.ReadToEnd);

        _timer = new(_ =>
        {
            if (DateTime.UtcNow - _asked > Patience)
            {
                Dispose();
            }
        });
        _timer.Change(Patience, Patience);
    }

    /// <summary>Whether it still follows. Nobody looked at it for a while, or the device is gone.</summary>
    public bool IsOver { get; private set; }

    /// <summary>The newest first.</summary>
    public IReadOnlyList<LogEntry> Read()
    {
        _asked = DateTime.UtcNow;

        lock (_lock)
        {
            IsOver |= _process is { HasExited: true };
            return [.. _entries];
        }
    }

    public void Take(string line)
    {
        lock (_lock)
        {
            if (LogEntry.Read(line, _number + 1) is not { } entry)
            {
                return;
            }

            if (_entries.First is { } last && last.Value.GoesOnWith(entry))
            {
                last.Value = last.Value with { Text = $"{last.Value.Text}\n{entry.Text}" };
                return;
            }

            _number++;
            _entries.AddFirst(entry);

            if (_entries.Count > MostKept)
            {
                _entries.RemoveLast();
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (IsOver || _process is null)
            {
                return;
            }

            IsOver = true;
            _timer?.Dispose();

            try
            {
                _process.Kill();
            }
            catch (InvalidOperationException)
            {
                // It ended by itself.
            }
        }
    }
}
