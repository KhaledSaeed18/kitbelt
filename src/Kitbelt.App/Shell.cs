using System.Diagnostics;
using System.Runtime.InteropServices;
using Kitbelt.Core;
using Kitbelt.Native;
using Kitbelt.Tools;
using Kitbelt.Tools.Copied;
using Kitbelt.Tools.LocalHttps;
using Kitbelt.Tools.Own;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Kitbelt;

/// <summary>
/// Keeps Kitbelt at hand: the window, search from anywhere, the tray icon and the saved settings.
/// </summary>
internal sealed class Shell
{
    private readonly Storage _storage;
    private readonly GlobalShortcuts _shortcuts;
    private readonly TrayIcon _tray;
    private readonly WindowsStart _start;
    private readonly MainWindow _window;
    private readonly string? _toolsProblem;
    private readonly IReadOnlyList<Tool> _builtIn;
    private readonly OwnToolsWatcher _ownWatcher;
    private OwnToolList _own;
    private SearchWindow? _search;
    private ShortcutPlan _plan = new(new Dictionary<Shortcut, Tool?>(), []);
    private string? _shortcutProblem;
    private string? _lookProblem;
    private string? _tip;
    private bool _quitting;

    /// <param name="name">How a second start of the app finds this one.</param>
    public Shell(StartOptions options, string name)
    {
        _storage = new Storage(options.SettingsFolder);
        _storage.SettingsEdited += UseSettings;

        try
        {
            _builtIn = options.ToolsFile is { } file ? ReadTools(file) : ToolList.All;
            _ = new ToolCatalog(ToolGroups.All, _builtIn);
        }
        catch (Exception wrong) when (wrong is ToolFileException or ArgumentException)
        {
            _builtIn = ToolList.All;
            _toolsProblem = wrong.Message;
        }

        CopiedTool.Source = new CopiedThings();
        _own = ReadOwn();
        App.Toolbox = new Toolbox([.. _builtIn, .. _own.Tools]);
        _ownWatcher = new OwnToolsWatcher(options.SettingsFolder);
        _ownWatcher.Changed += UseOwn;

        _start = new WindowsStart(options.HasUsualSettings ? "Kitbelt" : name, options);
        _window = new MainWindow(_storage.Memory.Value.Window);
        _window.Closed += Window_Closed;
        _window.SettingsRequested += OpenSettings;

        var messages = new MessageWindow(name);
        messages.Received += (message, _, _) =>
        {
            if (message == RunningKitbelt.ShowMessage)
            {
                ShowWindow();
            }
            else if (message == RunningKitbelt.QuitMessage)
            {
                Quit();
            }
        };

        _shortcuts = new GlobalShortcuts(messages);
        _shortcuts.Pressed += Open;
        App.Toolbox.Shortcuts = _shortcuts;

        _tray = new TrayIcon(messages, MainWindow.IconFile)
        {
            Menu = () =>
            [
                new("Open Kitbelt", ShowWindow),
                new(App.Toolbox.Shortcut is { } keys ? $"Search\t{keys}" : "Search", Search),
                new(),
                .. App.Toolbox.Background.On.Select(tool =>
                    new TrayEntry($"Turn off {NameOf(tool)}", () => App.Toolbox.Background.Stop(tool))),
                new("Start with Windows", ToggleStart, _start.IsOn),
                new("Edit settings file", OpenSettings),
                new("Quit Kitbelt", Quit),
            ],
        };
        _tray.Clicked += ShowWindow;

        UseSettings();
        App.Toolbox.Home.Changed += SaveHome;
        App.Toolbox.Options.Changed += SaveOptions;
        App.Toolbox.Arrangement.Changed += SaveArrangement;
        App.Toolbox.ShortcutChosen += SaveShortcut;
        App.Toolbox.LookChosen += SaveLook;
        App.Toolbox.FindsEverythingChosen += SaveFindsEverything;
        App.Toolbox.ToolOpened += Open;
        App.Toolbox.SettingsOpened += ShowWindow;
        App.Toolbox.Background.Changed += ShowTip;
        App.Toolbox.Background.Ended += (tool, reason) => _tray.Tell($"{NameOf(tool)} is off", reason);

        App.Toolbox.Background.Told += (tool, alert) => _tray.Tell(alert.Title, alert.Text, () => App.Toolbox.Open(tool));

        KeepTexts();
        KeepOn();
        App.Toolbox.Sources.RefreshSoon();

        var alerts = new AlertWatcher(App.Toolbox);
        alerts.Alerted += (tool, alert) => _tray.Tell(alert.Title, alert.Text, () => App.Toolbox.Open(tool));

        var snippets = new SnippetRunner(App.Toolbox);
        snippets.Refused += reason => _tray.Tell("Snippets don't work", $"Windows doesn't allow it. {reason}");

        // It asks Windows for certificates, which takes a moment.
        _ = Task.Run(LocalHttpsTool.Resume);

        // What was typed, and what runs in the background, is worth more than a clean end.
        Application.Current.UnhandledException += (_, mistake) =>
        {
            mistake.Handled = true;
            _window.ShowProblem("Something in Kitbelt went wrong", mistake.Message, aboutSettings: false);
        };
    }

    public void ShowWindow() => _window.Present();

    private static string NameOf(Tool tool) => App.Toolbox.Arrangement.Current(tool).Name;

    /// <summary>The tools of a file. Those that are built in already work there too.</summary>
    private static IReadOnlyList<Tool> ReadTools(string file) =>
        [.. ToolFile.Read(file).Select(tool => ToolList.All.FirstOrDefault(built => built.Id == tool.Id) ?? tool)];

    /// <summary>
    /// A screen tool starts at once and needs no window. When it was opened from another app, that app
    /// stays in front.
    /// </summary>
    private void Open(Tool tool)
    {
        if (tool is BackgroundTool { StartsWhenOpened: true } background)
        {
            Switch(background);
            return;
        }

        if (tool is not ScreenTool screen)
        {
            ShowWindow();
            return;
        }

        // First the page gets ready, because it would take the focus away from the screen.
        DispatcherQueue.GetForCurrentThread().TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            App.Toolbox.Screen.Start(screen);

            if (App.Toolbox.Screen.Problem is not null)
            {
                ShowWindow();
            }
        });
    }

    /// <summary>
    /// Turns it on, or off when it is opened again. On Kitbelt's own page it stays on, or else nobody
    /// could get to its options meanwhile.
    /// </summary>
    private void Switch(BackgroundTool tool)
    {
        var background = App.Toolbox.Background;
        var openedOver = _search?.OpenedOver ?? 0;
        var isInKitbelt = openedOver == 0 ? MainWindow.IsInFront : openedOver == MainWindow.Handle;

        if (tool.Picture is { Value: null })
        {
            // Its page asks for an image first.
            ShowWindow();
            return;
        }

        if (!background.On.Contains(tool))
        {
            background.Start(tool, tool.Ends[0]);

            if (background.Problem is not null)
            {
                ShowWindow();
                return;
            }
        }
        else if (!isInKitbelt)
        {
            background.Stop(tool);
        }

        if (openedOver != 0)
        {
            // The page takes the focus when it is ready, even in a hidden window, and nobody could go on typing.
            DispatcherQueue.GetForCurrentThread().TryEnqueue(
                DispatcherQueuePriority.Low, () => MainWindow.GiveBack(openedOver));
        }
    }

    /// <summary>Gives background tools back what they kept, and remembers what changes.</summary>
    private void KeepTexts()
    {
        var queue = DispatcherQueue.GetForCurrentThread();

        foreach (var tool in _builtIn.OfType<BackgroundTool>())
        {
            if (tool.Text is not { } text)
            {
                continue;
            }

            // One that can't be read any more is left out.
            text.Use(_storage.Memory.Value.Kept.GetValueOrDefault(tool.Id) ?? "");
            text.Changed += () => queue.TryEnqueue(() =>
            {
                var memory = _storage.Memory.Value;
                _storage.Memory.Save(memory with { Kept = new(memory.Kept) { [tool.Id] = text.Value } });
            });
        }
    }

    /// <summary>Turns on again what was on before, and remembers it for the next time.</summary>
    private void KeepOn()
    {
        var background = App.Toolbox.Background;
        var saved = _storage.Memory.Value.On;

        foreach (var tool in _builtIn.OfType<BackgroundTool>().Where(tool => tool.ReturnsAfterStart && saved.Contains(tool.Id)))
        {
            background.Start(tool, tool.Ends[0]);
        }

        background.Changed += () =>
        {
            string[] on = [.. background.On.Where(tool => tool.ReturnsAfterStart).Select(tool => tool.Id).Order()];

            if (!on.SequenceEqual(_storage.Memory.Value.On))
            {
                _storage.Memory.Save(_storage.Memory.Value with { On = on });
            }
        };
    }

    private void Open(Shortcut shortcut)
    {
        if (_plan.Tools.GetValueOrDefault(shortcut) is BackgroundTool { StartsWhenOpened: true, Picture: null or { Value: not null } } background
            && ScreenAiming.IsOn)
        {
            // Its page would take the focus, and that ends the aiming.
            App.Toolbox.Home.MarkUsed(background);
            Switch(background);
        }
        else if (_plan.Tools.GetValueOrDefault(shortcut) is { } tool)
        {
            App.Toolbox.Open(tool);
        }
        else
        {
            Search();
        }
    }

    private void Search()
    {
        _search ??= new SearchWindow();
        _search.Toggle();
    }

    private void ToggleStart()
    {
        var isWanted = !_start.IsOn;
        _start.Use(isWanted, isAsked: true);
        _storage.Settings.Save(_storage.Settings.Value with { StartWithWindows = isWanted });
        ShowProblem();

        if (_start.Problem is not null)
        {
            ShowWindow();
        }
    }

    private OwnToolList ReadOwn() => OwnTools.Read(OwnTools.FolderIn(SettingsFolder.Current), _builtIn);

    /// <summary>A tool of the user's own is new, different or gone.</summary>
    private void UseOwn()
    {
        _own = ReadOwn();
        App.Toolbox.Use([.. _builtIn, .. _own.Tools]);
        UseShortcuts();
    }

    /// <summary>Applies the settings, at the start and whenever the file was edited.</summary>
    private void UseSettings()
    {
        var settings = _storage.Settings.Value;

        // A file with a mistake says nothing about it, so the entry stays as it is.
        if (_storage.Settings.Problem is null)
        {
            _start.Use(settings.StartWithWindows);
        }

        UseLook();
        App.Toolbox.Sources.IsOn = settings.FindEverything;
        App.Toolbox.Options.Restore(settings.Tools);
        App.Toolbox.Arrangement.Restore(settings.Hidden, settings.Names, settings.Groups, settings.Shortcuts);
        App.Toolbox.Home.Restore(settings.Pinned, _storage.Memory.Value.Recent);
        UseShortcuts();
    }

    /// <summary>Applies the shortcuts for search and for the tools that are shown.</summary>
    private void UseShortcuts()
    {
        _plan = ShortcutPlan.From(_storage.Settings.Value.Shortcut, App.Toolbox.Arrangement);

        var refused = _shortcuts.Use([.. _plan.Tools.Keys]);
        var problems = _plan.Problems
            .Concat(refused.Select(shortcut =>
                $"Windows or another app already uses {shortcut} for {ShortcutPlan.NameOf(_plan.Tools[shortcut])}."))
            .ToArray();

        _shortcutProblem = problems.Length == 0 ? null : string.Join('\n', problems);
        App.Toolbox.Shortcut = _plan.Tools
            .Where(entry => entry.Value is null && !refused.Contains(entry.Key))
            .Select(entry => entry.Key)
            .FirstOrDefault();
        ShowTip();
        ShowProblem();
    }

    private void SaveShortcut(Shortcut? shortcut)
    {
        _storage.Settings.Save(_storage.Settings.Value with { Shortcut = shortcut?.ToString() ?? "" });
        UseShortcuts();
    }

    private void SaveFindsEverything(bool isWanted)
    {
        _storage.Settings.Save(_storage.Settings.Value with { FindEverything = isWanted });
        App.Toolbox.Sources.IsOn = isWanted;
        ShowProblem();
    }

    private void UseLook()
    {
        var look = _storage.Settings.Value.Look;
        var problems = App.Appearance.Use(look);
        _lookProblem = problems.Count == 0 ? null : string.Join('\n', problems);
        App.Toolbox.Look = look;
    }

    private void SaveLook(LookSettings look)
    {
        _storage.Settings.Save(_storage.Settings.Value with { Look = look });
        UseLook();
        ShowProblem();
    }

    /// <summary>The icon next to the clock tells what is on, or else how to search.</summary>
    private void ShowTip()
    {
        var background = App.Toolbox.Background;
        var tip = background.On.FirstOrDefault() is { } tool
            ? $"{NameOf(tool)}: {background.Describe(tool)}"
            : App.Toolbox.Shortcut is { } keys ? $"Kitbelt ({keys} to search)" : "Kitbelt";

        if (tip != _tip)
        {
            _tip = tip;
            _tray.SetTip(tip);
        }
    }

    private void SaveHome()
    {
        var home = App.Toolbox.Home;

        if (!home.PinnedIds.SequenceEqual(_storage.Settings.Value.Pinned))
        {
            _storage.Settings.Save(_storage.Settings.Value with { Pinned = home.PinnedIds.ToArray() });
        }

        if (!home.RecentIds.SequenceEqual(_storage.Memory.Value.Recent))
        {
            _storage.Memory.Save(_storage.Memory.Value with { Recent = home.RecentIds.ToArray() });
        }

        ShowProblem();
    }

    private void SaveOptions()
    {
        var chosen = App.Toolbox.Options.Saved;

        if (chosen != _storage.Settings.Value.Tools)
        {
            _storage.Settings.Save(_storage.Settings.Value with { Tools = chosen });
            ShowProblem();
        }
    }

    private void SaveArrangement()
    {
        var chosen = App.Toolbox.Arrangement;
        var settings = _storage.Settings.Value;

        if (chosen.Hidden != settings.Hidden || chosen.Names != settings.Names
            || chosen.Groups != settings.Groups || chosen.Shortcuts != settings.Shortcuts)
        {
            _storage.Settings.Save(settings with
            {
                Hidden = chosen.Hidden,
                Names = chosen.Names,
                Groups = chosen.Groups,
                Shortcuts = chosen.Shortcuts,
            });
            UseShortcuts();
        }
    }

    private void ShowProblem()
    {
        if (_storage.Settings.Problem is { } settings)
        {
            _window.ShowProblem("The settings file can't be used", settings, aboutSettings: true);
        }
        else if (_shortcutProblem is not null)
        {
            _window.ShowProblem("A shortcut doesn't work", _shortcutProblem, aboutSettings: true);
        }
        else if (_lookProblem is not null)
        {
            _window.ShowProblem("A part of the look can't be used", _lookProblem, aboutSettings: true);
        }
        else if (_start.Problem is not null)
        {
            _window.ShowProblem("Windows doesn't let Kitbelt change what starts with it", _start.Problem, aboutSettings: false);
        }
        else if (_own.Problems.Count > 0)
        {
            _window.ShowProblem(
                _own.Problems.Count == 1 ? "A tool of your own can't be used" : "Some tools of your own can't be used",
                string.Join('\n', _own.Problems.Select(problem => $"{problem.Key}: {problem.Value}")),
                aboutSettings: false);
        }
        else
        {
            _window.ShowProblem("The tool list can't be read", _toolsProblem, aboutSettings: false);
        }
    }

    private void Window_Closed(object sender, WindowEventArgs args)
    {
        if (_quitting)
        {
            return;
        }

        args.Handled = true;
        SaveWindow();
        _window.AppWindow.Hide();
        FreeMemory();

        if (!_storage.Memory.Value.ToldItKeepsRunning)
        {
            var search = App.Toolbox.Shortcut is { } keys ? $"Press {keys} to search from anywhere. " : "";
            _tray.Tell("Kitbelt keeps running", $"{search}To quit, right-click its icon next to the clock.");
            _storage.Memory.Save(_storage.Memory.Value with { ToldItKeepsRunning = true });
        }
    }

    /// <summary>
    /// Nobody waits for a hidden window, so it is a good moment to give back what large texts took.
    /// </summary>
    private static void FreeMemory() => Task.Run(() =>
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);

        // Windows takes back what isn't in use, and gives it again as soon as it is needed.
        SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1);
    });

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentProcess();

    [DllImport("kernel32.dll")]
    private static extern bool SetProcessWorkingSetSize(nint process, nint minimum, nint maximum);

    private void OpenSettings()
    {
        if (!File.Exists(_storage.Settings.Path))
        {
            _storage.Settings.Save(_storage.Settings.Value);
        }

        try
        {
            Process.Start(new ProcessStartInfo(_storage.Settings.Path) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // No app opens JSON files here, so show where the file is.
            Process.Start("explorer.exe", $"/select,\"{_storage.Settings.Path}\"");
        }
    }

    private void SaveWindow()
    {
        if (_window.Spot is { } spot && spot != _storage.Memory.Value.Window)
        {
            _storage.Memory.Save(_storage.Memory.Value with { Window = spot });
        }
    }

    private void Quit()
    {
        _quitting = true;
        SaveWindow();
        _tray.Remove();
        Application.Current.Exit();
    }
}
