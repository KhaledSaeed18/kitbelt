using System.ComponentModel;
using Kitbelt.Controls;
using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Kitbelt.Pages;

/// <summary>Every tool, also the hidden ones, with a switch to show it and a button to change it.</summary>
public sealed partial class SettingsPage : Page
{
    private readonly ToolArrangement _arrangement = App.Toolbox.Arrangement;
    private SettingsGroup[] _groups = [];

    public SettingsPage()
    {
        InitializeComponent();
        ShowTools();

        Loaded += (_, _) => App.Toolbox.Arranged += ShowTools;
        Unloaded += (_, _) => App.Toolbox.Arranged -= ShowTools;
    }

    public static Visibility WhenAny(string text) => text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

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
        await new ToolDialog(((SettingsRow)((Button)sender).Tag).Tool) { XamlRoot = XamlRoot }.ShowAsync();
}

public sealed record SettingsGroup(string Name, IReadOnlyList<SettingsRow> Rows);

public sealed partial class SettingsRow(Tool tool) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public Tool Tool { get; private set; } = tool;

    public string Icon => Tool.Icon;

    public string Name => Tool.Name;

    public string CustomizeName => $"Customize {Name}";

    /// <summary>The original name, when the user gave it another one.</summary>
    public string Note => App.Toolbox.Arrangement.Original(Tool).Name is var original && original != Name ? original : "";

    public bool IsShown => !App.Toolbox.Arrangement.IsHidden(Tool);

    public void Refresh()
    {
        Tool = App.Toolbox.Arrangement.Current(Tool);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}
