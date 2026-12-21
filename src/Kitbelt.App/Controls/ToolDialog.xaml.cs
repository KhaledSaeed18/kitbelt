using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Kitbelt.Controls;

/// <summary>Everything the user can change about how a tool shows up.</summary>
public sealed partial class ToolDialog : ContentDialog
{
    private readonly ToolArrangement _arrangement = App.Toolbox.Arrangement;
    private readonly Tool _tool;
    private readonly Tool _original;

    public ToolDialog(Tool tool)
    {
        InitializeComponent();
        RequestedTheme = App.Appearance.Mode;

        _tool = _arrangement.Current(tool);
        _original = _arrangement.Original(tool);

        // An empty group isn't in the menu, so it is no place to look for one, except the user's own.
        var groups = ToolGroups.All
            .Where(group => group == ToolGroups.Mine || group == _original.Group || group == _tool.Group
                || App.Toolbox.Catalog.GroupsWithTools.Contains(group))
            .ToArray();

        Title = $"Customize {_original.Name}";
        ToolName.Text = _tool.Name;
        ToolName.PlaceholderText = _original.Name;
        Group.ItemsSource = groups;
        Group.SelectedItem = _tool.Group;
        Shown.IsOn = !_arrangement.IsHidden(_tool);
        Keys.Show("Shortcut, from any app", _tool, _arrangement.ShortcutOf(_tool));
        ShowNote();

        if (_tool.Name != _original.Name || _tool.Group != _original.Group || !Shown.IsOn || Keys.Value is not null)
        {
            SecondaryButtonText = "Reset";
        }
    }

    private void Shown_Toggled(object sender, RoutedEventArgs e) => ShowNote();

    private void ShowNote() =>
        HiddenNote.Visibility = Shown.IsOn ? Visibility.Collapsed : Visibility.Visible;

    private void Save_Click(ContentDialog sender, ContentDialogButtonClickEventArgs args) =>
        _arrangement.Change(_tool, ToolName.Text, (ToolGroup)Group.SelectedItem, !Shown.IsOn, Keys.Value);

    private void Reset_Click(ContentDialog sender, ContentDialogButtonClickEventArgs args) =>
        _arrangement.Change(_tool, "", _original.Group, hidden: false);
}
