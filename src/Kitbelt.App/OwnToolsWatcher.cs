using Kitbelt.Tools.Own;
using Microsoft.UI.Dispatching;

namespace Kitbelt;

/// <summary>Tells when the user adds, changes or removes a tool of their own.</summary>
internal sealed class OwnToolsWatcher
{
    // Editors write a file in several steps, and a copied folder comes one file after the other.
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(300);

    private readonly string _settingsFolder;
    private readonly DispatcherQueueTimer _pause;
    private readonly FileSystemWatcher? _watcher;

    /// <param name="settingsFolder">The folder above the one with the tools, because that one may not be there yet.</param>
    public OwnToolsWatcher(string settingsFolder)
    {
        _settingsFolder = settingsFolder;

        var queue = DispatcherQueue.GetForCurrentThread();
        _pause = queue.CreateTimer();
        _pause.Interval = Pause;
        _pause.IsRepeating = false;
        _pause.Tick += (_, _) => Changed?.Invoke();

        // The watcher calls from other threads.
        void Restart() => queue.TryEnqueue(() => _pause.Start());

        void Check(string path, bool isOnlyInside)
        {
            if (IsAboutTools(path, isOnlyInside))
            {
                Restart();
            }
        }

        try
        {
            _watcher = new FileSystemWatcher(settingsFolder) { IncludeSubdirectories = true };
            _watcher.Changed += (_, e) => Check(e.FullPath, isOnlyInside: true);
            _watcher.Created += (_, e) => Check(e.FullPath, isOnlyInside: false);
            _watcher.Deleted += (_, e) => Check(e.FullPath, isOnlyInside: false);
            _watcher.Renamed += (_, e) =>
            {
                Check(e.FullPath, isOnlyInside: false);
                Check(e.OldFullPath, isOnlyInside: false);
            };
            // Too much happened at once, such as an npm install next to a script. Some of it may have been a tool.
            _watcher.Error += (_, _) => Restart();
            _watcher.EnableRaisingEvents = true;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // New tools then need a restart, and all else works. The window already says what is wrong with the folder.
        }
    }

    /// <summary>Raised on the thread of the window.</summary>
    public event Action? Changed;

    /// <param name="isOnlyInside">Whether it is still there, so a folder is of no interest.</param>
    private bool IsAboutTools(string path, bool isOnlyInside)
    {
        var parts = Path.GetRelativePath(OwnTools.FolderIn(_settingsFolder), path).Split('\\');

        return parts switch
        {
            [".."] or ["..", ..] => false,
            [_, var file] => file.Equals(OwnTools.FileName, StringComparison.OrdinalIgnoreCase),
            [_] => !isOnlyInside,
            _ => false,
        };
    }
}
