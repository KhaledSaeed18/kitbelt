using System.ComponentModel;
using System.Diagnostics;
using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Links;
using Microsoft.UI.Dispatching;

namespace Kitbelt;

/// <summary>What search finds besides tools: apps, projects, links and files. It is read again when search opens.</summary>
public sealed class SearchSources
{
    // New files should be there soon, and reading all names takes a moment of work.
    private static readonly TimeSpan ReadFilesEvery = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ReadAppsEvery = TimeSpan.FromMinutes(10);

    private readonly DispatcherQueue _queue = DispatcherQueue.GetForCurrentThread();
    private IReadOnlyList<SearchResult> _apps = [];
    private FileNames _files = FileNames.None;
    private DateTime _filesRead;
    private DateTime _appsRead;
    private bool _isReading;

    /// <summary>Raised when there is something new to find.</summary>
    public event Action? Changed;

    /// <summary>Whether the user wants to find more than tools.</summary>
    public bool IsOn
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;

            if (!value)
            {
                Others = [];
                _files = FileNames.None;
                _filesRead = default;
            }

            Changed?.Invoke();
        }
    }

    /// <summary>All but the files, which are too many for one list.</summary>
    public IReadOnlyList<SearchResult> Others { get; private set; } = [];

    public FileNames Files => _files;

    /// <summary>Reads what may have changed. Search works with what is known until it is done.</summary>
    public async void Refresh()
    {
        if (!IsOn || _isReading)
        {
            return;
        }

        _isReading = true;

        try
        {
            // Links first, because they are quick and the user may just have made one.
            var links = await Task.Run(() => LinksTool.Saved().Select(link => SearchResult.OfLink(link.Name, link.Target)).ToArray());
            Use([.. _apps, .. links, .. Others.Where(other => other.Kind == "Project")], _files);

            if (IsOlder(_appsRead, ReadAppsEvery))
            {
                _apps = await OwnThread.Run(() => InstalledApps.Read().Select(SearchResult.Of).ToArray());
                _appsRead = DateTime.UtcNow;
            }

            var projects = await OwnThread.Run(() => ProjectFolders.Known()
                .Select(found => SearchResult.OfProject(found.Project.Name, found.Project.Folder + Path.DirectorySeparatorChar))
                .ToArray());
            Use([.. _apps, .. links, .. projects], _files);

            if (IsOlder(_filesRead, ReadFilesEvery))
            {
                var files = await OwnThread.Run(FileNames.Read);
                _filesRead = DateTime.UtcNow;
                Use(Others, files);
            }
        }
        finally
        {
            _isReading = false;
        }
    }

    /// <summary>Reads everything a moment after the start, so that the first search finds it.</summary>
    public void RefreshSoon()
    {
        var pause = _queue.CreateTimer();
        pause.Interval = TimeSpan.FromSeconds(3);
        pause.IsRepeating = false;
        pause.Tick += (_, _) => Refresh();
        pause.Start();
    }

    /// <summary>Opens what was found, or shows it in its folder.</summary>
    /// <returns>Why that isn't possible, or null.</returns>
    public static string? Open(SearchResult result)
    {
        var isPath = Path.IsPathFullyQualified(result.Target);

        if (isPath && !Path.Exists(result.Target))
        {
            return $"{result.Target} isn't there anymore.";
        }

        try
        {
            if (result.IsOnlyShown)
            {
                ShowInFolder(result.Target);
            }
            else if (isPath && Directory.Exists(result.Target))
            {
                FolderWindow.OnThisScreen(() => Process.Start(new ProcessStartInfo(result.Target) { UseShellExecute = true })?.Dispose());
            }
            else
            {
                Process.Start(new ProcessStartInfo(result.Target) { UseShellExecute = true })?.Dispose();
            }

            return null;
        }
        catch (Win32Exception) when (isPath)
        {
            // No app opens this kind of file, so show where it is.
            ShowInFolder(result.Target);
            return null;
        }
        catch (Win32Exception problem)
        {
            return $"{result.Name} can't be opened. {problem.Message}";
        }
    }

    private static void ShowInFolder(string file) =>
        FolderWindow.OnThisScreen(() => Process.Start("explorer.exe", $"/select,\"{file}\"").Dispose());

    private static bool IsOlder(DateTime read, TimeSpan limit) => DateTime.UtcNow - read is var age && (age > limit || age < TimeSpan.Zero);

    private void Use(IReadOnlyList<SearchResult> others, FileNames files)
    {
        // It may have been turned off in the meantime.
        if (!IsOn)
        {
            return;
        }

        (Others, _files) = (others, files);
        Changed?.Invoke();
    }
}
