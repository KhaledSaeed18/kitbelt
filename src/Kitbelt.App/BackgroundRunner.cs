using System.ComponentModel;
using Kitbelt.Core;
using Microsoft.UI.Dispatching;

namespace Kitbelt;

/// <summary>Knows which background tools are on, and turns them off when their time has come.</summary>
public sealed class BackgroundRunner
{
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(5);

    private readonly ToolOptions _options;
    private readonly DispatcherQueueTimer _checkAgain;
    private readonly Dictionary<BackgroundTool, (BackgroundRun Run, IDisposable Work, IReadOnlyDictionary<string, string> Chosen)> _on = [];
    private bool _checking;

    public BackgroundRunner(ToolOptions options)
    {
        _options = options;
        _options.Changed += UseOptions;

        // It only runs while something is on.
        _checkAgain = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _checkAgain.Interval = CheckEvery;
        _checkAgain.Tick += (_, _) => Check();
    }

    /// <summary>Raised when a tool was turned on or off, and while one is on, every few seconds.</summary>
    public event Action? Changed;

    /// <summary>Raised when a tool stopped by itself, with the reason.</summary>
    public event Action<BackgroundTool, string>? Ended;

    /// <summary>Raised when a tool that is on has something to tell.</summary>
    public event Action<BackgroundTool, Alert>? Told;

    /// <summary>Why the last one couldn't be turned on.</summary>
    public string? Problem { get; private set; }

    public IReadOnlyCollection<BackgroundTool> On => _on.Keys;

    /// <summary>When the tool stops or tells something, in a few words, or null while it is off.</summary>
    public string? Describe(BackgroundTool tool) =>
        _on.TryGetValue(tool, out var on) ? (on.Work as IReminder)?.Describe() ?? on.Run.Describe(DateTime.UtcNow) : null;

    public void Start(BackgroundTool tool, BackgroundEnd end)
    {
        Run(tool, new BackgroundRun(end, DateTime.UtcNow));
        Changed?.Invoke();
    }

    public void Stop(BackgroundTool tool)
    {
        if (_on.Remove(tool, out var on))
        {
            on.Work.Dispose();
        }

        if (_on.Count == 0)
        {
            _checkAgain.Stop();
        }

        Changed?.Invoke();
    }

    private void Run(BackgroundTool tool, BackgroundRun run)
    {
        try
        {
            // The new one starts before the old one ends, so there is no gap.
            var chosen = _options.Of(tool);
            var work = tool.Start(chosen);
            _on.GetValueOrDefault(tool).Work?.Dispose();
            _on[tool] = (run, work, chosen);
            _checkAgain.Start();
            Problem = null;
        }
        catch (Win32Exception problem)
        {
            Problem = $"Windows doesn't allow it. {problem.Message}";
        }
    }

    /// <summary>Only for those with other options now, because a tool that starts again forgets what it was doing.</summary>
    private void UseOptions()
    {
        foreach (var (tool, on) in _on.ToArray())
        {
            if (!ToolOptions.AreSame(on.Chosen, _options.Of(tool)))
            {
                Run(tool, on.Run);
            }
        }
    }

    private async void Check()
    {
        if (_checking)
        {
            return;
        }

        _checking = true;

        foreach (var (tool, (run, work, _)) in _on.ToArray())
        {
            var (isThere, alert) = await Task.Run(() => (IsThere(run.End.While), (work as IReminder)?.Ask()));

            // It may have been turned off or on again in the meantime.
            if (_on.TryGetValue(tool, out var now) && now.Run == run && run.IsOver(DateTime.UtcNow, isThere))
            {
                Stop(tool);
                Ended?.Invoke(tool, run.DescribeEnd());
            }
            else if (alert is not null && now.Work == work)
            {
                Told?.Invoke(tool, alert);
            }
        }

        _checking = false;
        Changed?.Invoke();
    }

    private static bool IsThere(WatchedThing? thing)
    {
        try
        {
            return thing?.IsThere() ?? true;
        }
        catch (Exception)
        {
            // Windows didn't answer this time, which says nothing about the thing itself.
            return true;
        }
    }
}
