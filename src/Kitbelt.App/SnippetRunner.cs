using System.ComponentModel;
using Kitbelt.Core;
using Kitbelt.Native;
using Kitbelt.Tools.Snippets;
using Microsoft.UI.Dispatching;

namespace Kitbelt;

/// <summary>Replaces snippets while the user types, for as long as they want it and the tool is shown.</summary>
internal sealed class SnippetRunner
{
    private readonly Toolbox _toolbox;
    private readonly string _folder;
    private readonly DispatcherQueueTimer _pause;
    private FileSystemWatcher? _watcher;
    private SnippetTyper? _typer;
    private bool _isOn;

    public SnippetRunner(Toolbox toolbox)
    {
        var queue = DispatcherQueue.GetForCurrentThread();

        _toolbox = toolbox;
        _folder = Path.Combine(SettingsFolder.Current, "snippets");
        SnippetsTool.Switch = isOn => queue.TryEnqueue(() =>
        {
            var (option, choice) = SnippetsTool.ChoiceFor(isOn);
            toolbox.Options.Choose(SnippetsTool.Tool, option, choice);
        });

        // Editors write a file in several steps, so wait until they are done.
        _pause = queue.CreateTimer();
        _pause.Interval = TimeSpan.FromMilliseconds(300);
        _pause.IsRepeating = false;
        _pause.Tick += (_, _) => Restart();

        toolbox.Options.Changed += Use;
        toolbox.Arranged += Use;
        Use();
    }

    /// <summary>Raised when Windows doesn't allow it, with the reason.</summary>
    public event Action<string>? Refused;

    private void Use()
    {
        var isOn = _toolbox.Arrangement.Shown.Any(tool => tool.Id == SnippetsTool.Tool.Id)
            && SnippetsTool.IsOn(_toolbox.Options.Of(SnippetsTool.Tool));

        if (isOn != _isOn)
        {
            _isOn = isOn;
            Restart();
        }
    }

    /// <summary>Begins with the snippets as they are now, or stops.</summary>
    private async void Restart()
    {
        _typer?.Dispose();
        _typer = null;

        if (!_isOn)
        {
            _watcher?.Dispose();
            _watcher = null;
            return;
        }

        Watch();
        var texts = await Task.Run(SnippetsTool.Texts);

        // It may have been turned off in the meantime, or started again by a change of a file.
        if (!_isOn || _typer is not null || texts.Count == 0)
        {
            return;
        }

        try
        {
            _typer = new SnippetTyper(texts);
        }
        catch (Win32Exception problem)
        {
            Refused?.Invoke(problem.Message);
        }
    }

    private void Watch()
    {
        if (_watcher is not null)
        {
            return;
        }

        var queue = DispatcherQueue.GetForCurrentThread();

        // The watcher calls from another thread. A lambda, because WinUI can't take _pause.Start itself.
        void Later() => queue.TryEnqueue(() => _pause.Start());

        try
        {
            Directory.CreateDirectory(_folder);
            _watcher = new FileSystemWatcher(_folder) { IncludeSubdirectories = true };
            _watcher.Changed += (_, _) => Later();
            _watcher.Created += (_, _) => Later();
            _watcher.Deleted += (_, _) => Later();
            _watcher.Renamed += (_, _) => Later();
            _watcher.EnableRaisingEvents = true;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            // New snippets work after the next start then.
        }
    }
}
