using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Kitbelt.Controls;

/// <summary>Type a few letters, press Enter, and the tool opens. Used in the window and from anywhere.</summary>
public sealed partial class SearchPanel : UserControl
{
    // What the results are for. The text box reports a new letter a moment after it was typed.
    private string? _searched;

    public SearchPanel()
    {
        InitializeComponent();

        Loaded += (_, _) => FocusQuery();
    }

    /// <summary>Raised when the user is done, with or without opening a tool.</summary>
    public event Action? Closed;

    /// <summary>Raised when the panel may need more or less room.</summary>
    public event Action? ResultsChanged;

    /// <summary>Begins a new search.</summary>
    public void Start()
    {
        Query.Text = "";
        ShowResults();
        FocusQuery();
    }

    public void FocusQuery()
    {
        Query.Focus(FocusState.Programmatic);
        Query.SelectAll();
    }

    private void OpenTool(Tool tool)
    {
        Closed?.Invoke();
        App.Toolbox.Open(tool);
    }

    private void ShowResults()
    {
        _searched = Query.Text;

        var typed = _searched.Trim();
        var home = App.Toolbox.Home;

        // Before anything is typed, the same tools as on the home page are the best guess.
        var tools = typed.Length == 0
            ? home.Pinned.Concat(home.Recent).Take(ToolSearch.MaxResults).ToArray()
            : App.Toolbox.Search.Find(typed);

        Results.ItemsSource = tools;
        Results.Visibility = tools.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Message.Visibility = tools.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        Message.Text = typed.Length == 0
            ? "Type a few letters of a name, or of what you want to do."
            : $"No tool found for \"{typed}\".";

        Select(0);
        ResultsChanged?.Invoke();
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

    private void Query_TextChanged(object sender, TextChangedEventArgs e) => CatchUp();

    /// <summary>Searches again if the text is newer than the results.</summary>
    private void CatchUp()
    {
        if (Query.Text != _searched)
        {
            ShowResults();
        }
    }

    private void Query_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        CatchUp();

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
                Closed?.Invoke();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void Results_ItemClick(object sender, ItemClickEventArgs e) => OpenTool((Tool)e.ClickedItem);
}
