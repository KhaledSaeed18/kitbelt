using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Kitbelt.Controls;

/// <summary>Search on top of the page: type a few letters, press Enter, and the tool opens.</summary>
public sealed partial class SearchPanel : UserControl
{
    private Control? _focusedBefore;

    public SearchPanel()
    {
        InitializeComponent();
    }

    public void Open()
    {
        if (Visibility == Visibility.Collapsed)
        {
            _focusedBefore = FocusManager.GetFocusedElement(XamlRoot) as Control;
            Visibility = Visibility.Visible;
            Query.Text = "";
            ShowResults();
            UpdateLayout();
        }

        Query.Focus(FocusState.Programmatic);
        Query.SelectAll();
    }

    private void Close()
    {
        Visibility = Visibility.Collapsed;
        _focusedBefore?.Focus(FocusState.Programmatic);
    }

    private void OpenTool(Tool tool)
    {
        Close();
        App.Toolbox.Open(tool);
    }

    private void ShowResults()
    {
        var typed = Query.Text.Trim();
        var home = App.Toolbox.Home;

        // Before anything is typed, the same tools as on the home page are the best guess.
        IReadOnlyList<Tool> tools = typed.Length == 0
            ? [.. home.Pinned.Concat(home.Recent).Take(ToolSearch.MaxResults)]
            : App.Toolbox.Search.Find(typed);

        Results.ItemsSource = tools;
        Results.Visibility = tools.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Message.Visibility = tools.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        Message.Text = typed.Length == 0
            ? "Type a few letters of a name, or of what you want to do."
            : $"No tool found for \"{typed}\".";

        Select(0);
    }

    private void Select(int index)
    {
        var count = Results.Items.Count;
        if (count == 0)
        {
            Announce(Message.Text);
            return;
        }

        Results.SelectedIndex = (index + count) % count;
        Results.ScrollIntoView(Results.SelectedItem);
        Announce(((Tool)Results.SelectedItem).Name);
    }

    /// <summary>Tells screen readers what is selected, because the focus stays in the text box.</summary>
    private void Announce(string text) =>
        FrameworkElementAutomationPeer.FromElement(Query)?.RaiseNotificationEvent(
            AutomationNotificationKind.Other,
            AutomationNotificationProcessing.MostRecent,
            text,
            "SearchResult");

    private void Query_TextChanged(object sender, TextChangedEventArgs e) => ShowResults();

    private void Query_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Down:
                Select(Results.SelectedIndex + 1);
                break;
            case VirtualKey.Up:
                Select(Results.SelectedIndex - 1);
                break;
            case VirtualKey.Enter when Results.SelectedItem is Tool tool:
                OpenTool(tool);
                break;
            case VirtualKey.Escape:
                Close();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void Results_ItemClick(object sender, ItemClickEventArgs e) => OpenTool((Tool)e.ClickedItem);

    private void Outside_Tapped(object sender, TappedRoutedEventArgs e) => Close();
}
