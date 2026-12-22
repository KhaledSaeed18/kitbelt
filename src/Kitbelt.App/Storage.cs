using Kitbelt.Core;
using Microsoft.UI.Dispatching;

namespace Kitbelt;

/// <summary>The folder with the settings and what Kitbelt remembers.</summary>
public sealed class Storage
{
    private const int MaxTries = 10;

    private readonly FileSystemWatcher? _watcher;
    private readonly DispatcherQueueTimer _pause;
    private int _tries;
    private bool _isDifferent;

    public Storage(string folder)
    {
        Settings = new(Path.Combine(folder, "settings.json"), SettingsJson.Readable.Settings);
        Memory = new(Path.Combine(folder, "memory.json"), SettingsJson.Readable.Memory, isEdited: false);
        Settings.Load();
        Memory.Load();

        if (!File.Exists(Settings.Path))
        {
            // So there is something to open and edit from the start.
            Settings.Save(Settings.Value);
        }

        // Editors write a file in several steps, so wait until they are done.
        var queue = DispatcherQueue.GetForCurrentThread();
        _pause = queue.CreateTimer();
        _pause.Interval = TimeSpan.FromMilliseconds(200);
        _pause.IsRepeating = false;
        _pause.Tick += (_, _) =>
        {
            _isDifferent |= Settings.Load();

            // Another program, such as a virus scanner, only needs a moment.
            if (Settings.IsInUse && _tries++ < MaxTries)
            {
                _pause.Start();
                return;
            }

            _tries = 0;

            if (_isDifferent)
            {
                _isDifferent = false;
                SettingsEdited?.Invoke();
            }
        };

        if (Settings.IsInUse)
        {
            _pause.Start();
        }

        // The watcher calls from another thread. A lambda, because WinUI can't take _pause.Start itself.
        void Restart() => queue.TryEnqueue(() => _pause.Start());

        try
        {
            Directory.CreateDirectory(folder);
            _watcher = new FileSystemWatcher(folder, "settings.json");
            _watcher.Changed += (_, _) => Restart();
            _watcher.Created += (_, _) => Restart();
            _watcher.Renamed += (_, _) => Restart();
            _watcher.EnableRaisingEvents = true;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            // Without the folder, Kitbelt still works. Saving failed too, so the window says why.
        }
    }

    /// <summary>Raised when the settings file was changed by hand.</summary>
    public event Action? SettingsEdited;

    public JsonFile<Settings> Settings { get; }

    public JsonFile<Memory> Memory { get; }
}
