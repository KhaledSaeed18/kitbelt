using System.ComponentModel;
using Kitbelt.Controls;
using Kitbelt.Core;
using Kitbelt.Tools.Own;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Kitbelt.Pages;

/// <summary>Every tool, also the hidden ones, with a switch to show it and a button to change it.</summary>
public sealed partial class SettingsPage : Page
{
    private readonly ToolArrangement _arrangement = App.Toolbox.Arrangement;
    private SettingsGroup[] _groups = [];
    private bool _isWindowOpen;

    public SettingsPage()
    {
        InitializeComponent();
        ShowTools();
        ShowSearchKeys();
        ShowFindEverything();
        SearchKeys.Changed += () => App.Toolbox.ChooseShortcut(SearchKeys.Value);

        Loaded += (_, _) =>
        {
            App.Toolbox.Arranged += ShowTools;
            App.Toolbox.ShortcutChanged += ShowSearchKeys;
            App.Toolbox.SearchChanged += ShowFindEverything;
        };
        Unloaded += (_, _) =>
        {
            App.Toolbox.Arranged -= ShowTools;
            App.Toolbox.ShortcutChanged -= ShowSearchKeys;
            App.Toolbox.SearchChanged -= ShowFindEverything;
        };
    }

    /// <summary>After search opened the page, so the next Tab goes into it.</summary>
    public void TakeFocus()
    {
        IsTabStop = true;

        if (IsLoaded)
        {
            Focus(FocusState.Programmatic);
        }
        else
        {
            Loaded += (_, _) => Focus(FocusState.Programmatic);
        }
    }

    public static Visibility WhenAny(string text) => text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

    private void ShowSearchKeys() =>
        SearchKeys.Show("Search, from any app", null, App.Toolbox.Shortcut);

    private void ShowFindEverything() => FindEverything.IsOn = App.Toolbox.Sources.IsOn;

    private void FindEverything_Toggled(object sender, RoutedEventArgs e)
    {
        // It is also raised when the page fills it in.
        if (FindEverything.IsOn != App.Toolbox.Sources.IsOn)
        {
            App.Toolbox.ChooseFindsEverything(FindEverything.IsOn);
        }
    }

    private void ShowTools()
    {
        var groups = ToolGroups.All
            .Select(group => (Group: group, Tools: _arrangement.All.Where(tool => tool.Group == group).ToArray()))
            .Where(group => group.Tools.Length > 0)
            .ToArray();

        // Rows that are still there only change their text, so the place on the page and the focus stay.
        if (!groups.SelectMany(group => group.Tools.Select(tool => (group.Group.Name, tool.Id)))
            .SequenceEqual(_groups.SelectMany(group => group.Rows.Select(row => (group.Name, row.Tool.Id)))))
        {
            _groups =
            [
                .. groups.Select(group =>
                    new SettingsGroup(group.Group.Name, [.. group.Tools.Select(tool => new SettingsRow(tool))])),
            ];
            Groups.ItemsSource = _groups;
            return;
        }

        foreach (var row in _groups.SelectMany(group => group.Rows))
        {
            row.Refresh();
        }
    }

    private void Shown_Toggled(object sender, RoutedEventArgs e)
    {
        // It is also raised while the page fills in the switches.
        if (sender is ToggleSwitch { Tag: SettingsRow row } shown && shown.IsOn != row.IsShown)
        {
            _arrangement.SetHidden(row.Tool, !shown.IsOn);
        }
    }

    private async void Customize_Click(object sender, RoutedEventArgs e) =>
        await ShowWindow(new ToolDialog(((SettingsRow)((Button)sender).Tag).Tool) { XamlRoot = XamlRoot });

    /// <summary>Asks for what a tool needs, and then shows its folder, because the script goes there.</summary>
    private async void NewTool_Click(object sender, RoutedEventArgs e)
    {
        string? folder = null;
        var draft = new TextDraft("New tool", "", "Such as Make a slug", "", Save)
        {
            LineName = "Command",
            TextHint = "Such as slug.js, or node slug.js",
        };

        await ShowWindow(new TextDialog(draft, XamlRoot));

        if (folder is not null)
        {
            Tell(FolderWindow.Open(folder));
        }

        string? Save(string name, string run)
        {
            var builtIn = _arrangement.All.Where(tool => tool.Folder is null);
            (folder, var problem) = OwnTools.Add(OwnTools.FolderIn(SettingsFolder.Current), name, run, builtIn);
            return problem;
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = OwnTools.FolderIn(SettingsFolder.Current);

        try
        {
            Directory.CreateDirectory(folder);
            Tell(FolderWindow.Open(folder));
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            Tell(problem.Message);
        }
    }

    private void Tell(string? problem)
    {
        OwnProblem.Text = problem ?? "";
        OwnProblem.Visibility = WhenAny(OwnProblem.Text);
    }

    /// <summary>Two windows at once would end the app, and a button can be pressed twice.</summary>
    private async Task ShowWindow(ContentDialog window)
    {
        if (_isWindowOpen)
        {
            return;
        }

        _isWindowOpen = true;

        try
        {
            await window.ShowAsync();
        }
        finally
        {
            _isWindowOpen = false;
        }
    }
}

public sealed record SettingsGroup(string Name, IReadOnlyList<SettingsRow> Rows);

public sealed partial class SettingsRow(Tool tool) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public Tool Tool { get; private set; } = tool;

    public string Icon => Tool.Icon;

    public string Name => Tool.Name;

    public string CustomizeName => $"Customize {Name}";

    /// <summary>The original name, when the user gave it another one, and its shortcut.</summary>
    public string Note
    {
        get
        {
            var original = App.Toolbox.Arrangement.Original(Tool).Name;
            string?[] parts = [original == Name ? null : original, App.Toolbox.Arrangement.ShortcutOf(Tool)?.ToString()];
            return string.Join("   ", parts.Where(part => part is not null));
        }
    }

    public bool IsShown => !App.Toolbox.Arrangement.IsHidden(Tool);

    public void Refresh()
    {
        Tool = App.Toolbox.Arrangement.Current(Tool);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}
