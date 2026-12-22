using Kitbelt.Core;
using Kitbelt.Pages;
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

    // A text that the box of one line can't hold, and what the box shows instead.
    private (string Text, string Shown)? _pasted;

    // The text that the first results fit, and how many of them there are. The others were found by name.
    private string _forTools = "";
    private int _fitting;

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
        _pasted = null;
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
        var isFitting = Results.Items.IndexOf(tool) < _fitting;
        Closed?.Invoke();

        if (ReferenceEquals(tool, SettingsEntry.Tool))
        {
            App.Toolbox.OpenSettings();
            return;
        }

        if (isFitting && tool is TextTool textTool)
        {
            TextPage.Hand(textTool, _forTools);
        }

        App.Toolbox.Open(tool);
    }

    private void ShowResults()
    {
        _searched = Query.Text;

        if (_pasted?.Shown != _searched)
        {
            _pasted = null;
        }

        var typed = _searched.Trim();
        var home = App.Toolbox.Home;

        // Before anything is typed, the same tools as on the home page are the best guess.
        _forTools = _pasted?.Text ?? typed;
        var fitting = App.Toolbox.Search.FindFor(_forTools);
        _fitting = fitting.Count;

        IReadOnlyList<Tool> tools = typed.Length == 0
            ? [.. home.Pinned.Concat(home.Recent).Take(ToolSearch.MaxResults)]
            : _pasted is null
                ? [.. fitting.Concat(App.Toolbox.Search.Find(typed)).Distinct().Take(ToolSearch.MaxResults)]
                : fitting;

        Results.ItemsSource = tools;
        Results.Visibility = tools.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Message.Visibility = tools.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        Message.Text = typed.Length == 0
            ? "Type a few letters of a name, or of what you want to do. Or paste something."
            : _pasted is not null ? "No tool fits what you pasted. Type a few letters of a name instead."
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

    /// <summary>The box keeps only the first line, so a longer text is remembered next to it.</summary>
    private async void Query_Paste(object sender, TextControlPasteEventArgs e)
    {
        const int shownLength = 100;
        e.Handled = true;

        if (await ClipboardText.Get() is not { } copied)
        {
            return;
        }

        var text = copied.Trim();
        var isAll = Query.SelectionLength == Query.Text.Length;

        if (isAll && (text.Contains('\n') || text.Length > shownLength))
        {
            var line = text.Split('\r', '\n')[0];
            Query.Text = line[..Math.Min(line.Length, shownLength)].TrimEnd() + " …";
            _pasted = (copied, Query.Text);
            Query.Select(Query.Text.Length, 0);
            ShowResults();
        }
        else
        {
            Query.SelectedText = text.ReplaceLineEndings(" ");
            Query.Select(Query.SelectionStart + Query.SelectionLength, 0);
        }
    }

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
