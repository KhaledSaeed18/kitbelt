using System.ComponentModel;
using System.Diagnostics;
using Kitbelt.Controls;
using Kitbelt.Core;
using Kitbelt.Native;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace Kitbelt.Pages;

/// <summary>The page of every tool that shows a list. It stays up to date while it is on screen.</summary>
public sealed partial class ListPage : Page
{
    private static readonly TimeSpan ReadEvery = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ShowSuccessFor = TimeSpan.FromSeconds(5);

    // Nobody notices a shorter wait, and a text that is gone at once would only flicker.
    private static readonly TimeSpan QuietFor = TimeSpan.FromMilliseconds(400);

    // For a list about what is typed, which would otherwise begin anew with every letter.
    private static readonly TimeSpan TypingPause = TimeSpan.FromMilliseconds(300);

    // A list that takes long to read is read less often, so that the PC doesn't work on it all the time.
    private const int RestFor = 10;

    // What another list wants to be searched for here, until the page is shown.
    private static string _handed = "";

    private readonly ListLines _lines = [];
    private readonly DispatcherTimer _readAgain = new() { Interval = ReadEvery };
    private readonly DispatcherTimer _hideOutcome = new() { Interval = ShowSuccessFor };
    private readonly DispatcherTimer _typed = new() { Interval = TypingPause };
    private ListTool _tool = null!;
    private IReadOnlyList<ListSection>? _sections;
    private string _nothing = "";
    private CancellationTokenSource _asking = new();
    private TimeSpan _rest;
    private long _lastRead;
    private DoAction? _next;
    private string _searched = "";
    private XamlRoot? _root;
    private Visit _visit = new();

    public ListPage()
    {
        InitializeComponent();
        List.ItemsSource = _lines;

        _readAgain.Tick += (_, _) =>
        {
            if (Stopwatch.GetElapsedTime(_lastRead) > _rest)
            {
                Read();
            }
        };
        _typed.Tick += (_, _) =>
        {
            _typed.Stop();
            Read();
        };
        _hideOutcome.Tick += (_, _) =>
        {
            _hideOutcome.Stop();
            Outcome.IsOpen = false;
        };
    }

    public static Visibility ShownIfAny(object? value) =>
        value is null ? Visibility.Collapsed : Visibility.Visible;

    public static Visibility ShownIfMore(ListRow? row) =>
        row?.More.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public static string NameOfMain(ListRow? row) => $"{row?.Main?.Name} {row?.Name}";

    public static string NameOfMore(ListRow? row) => $"More for {row?.Name}";

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _visit = new();
        _asking.Cancel();
        _typed.Stop();
        _next = null;
        _hideOutcome.Stop();
        Outcome.IsOpen = false;

        // The rows of the same tool stay until they are read again, so the list isn't empty in between.
        if (!Equals(_tool, e.Parameter))
        {
            _tool = (ListTool)e.Parameter;
            _sections = null;
            _lines.Clear();
            Nothing.Text = "";
        }

        Header.Show(_tool);
        Options.Show(_tool);
        New.Content = _tool.New?.Name;
        New.Visibility = ShownIfAny(_tool.New);
        Layout.AllowDrop = _tool.TakesFiles;
        Search.PlaceholderText = _tool.SearchHint;
        Search.Text = _handed;
        Search.Select(_handed.Length, 0);
        Search.ClearUndoRedoHistory();
        _handed = "";

        // From one list to the next, the page stays on screen and isn't loaded again.
        if (IsLoaded)
        {
            Start();
        }
    }

    /// <summary>For a tool that is opened while it is already on screen. The next letter starts a new search.</summary>
    public void TakeFocus()
    {
        if (!IsWindowOpen())
        {
            Search.Focus(FocusState.Programmatic);
            Search.SelectAll();
        }
    }

    private void Start()
    {
        Search.Focus(FocusState.Programmatic);
        Read();
        _readAgain.Start();
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Options.Changed += Read;
        _root = XamlRoot;
        _root.Changed += Root_Changed;
        Start();
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Options.Changed -= Read;
        _root!.Changed -= Root_Changed;
        _readAgain.Stop();
        _hideOutcome.Stop();
        _typed.Stop();
        _asking.Cancel();
    }

    /// <summary>Rests while the window is hidden, because nobody looks at the list then.</summary>
    private void Root_Changed(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        if (sender.IsHostVisible == _readAgain.IsEnabled)
        {
            return;
        }

        if (sender.IsHostVisible)
        {
            Read();
            _readAgain.Start();
        }
        else
        {
            _readAgain.Stop();
        }
    }

    /// <summary>Reads in the background, and once more when something changed in the meantime.</summary>
    private async void Read()
    {
        var visit = _visit;
        visit.IsOutdated = true;

        if (visit.IsWorking)
        {
            return;
        }

        visit.IsWorking = true;

        while (visit.IsOutdated && visit == _visit)
        {
            visit.IsOutdated = false;

            var tool = _tool;
            var options = App.Toolbox.Options.Of(_tool);
            var typed = Search.Text;
            _asking = new();
            var stop = _asking.Token;
            var began = Stopwatch.GetTimestamp();

            try
            {
                var reading = Task.Run(() => tool.Answer?.Invoke(typed, options, stop) ?? new(tool.Read(options), ""));

                if (_sections is null && await Task.WhenAny(reading, Task.Delay(QuietFor)) != reading && visit == _visit)
                {
                    Nothing.Text = tool.Answer is null ? "Reading. The first time takes a moment." : "Looking. This can take a moment.";
                }

                var answer = await reading;

                if (visit == _visit)
                {
                    (_sections, _nothing) = answer;
                    _lastRead = Stopwatch.GetTimestamp();
                    _rest = Stopwatch.GetElapsedTime(began) * RestFor;
                    Show();
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                // The user typed on, and the next turn is about that.
            }
            catch (Exception problem)
            {
                // Windows may not answer this time. What is on screen stays, and it tries again soon.
                if (_sections is null && visit == _visit)
                {
                    Nothing.Text = $"The list can't be read right now. {problem.Message}";
                }
            }
        }

        visit.IsWorking = false;
    }

    private void Show()
    {
        if (_sections is null)
        {
            return;
        }

        // The list would hold on to the row that was first, and hide new ones above it.
        var isFromTop = Search.Text != _searched || List.ItemsPanelRoot is not ItemsStackPanel { FirstVisibleIndex: > 0 };
        _searched = Search.Text;
        var found = _tool.Answer is null ? ListSearch.Find(_sections, _searched) : _sections;
        _lines.Show(found);

        if (isFromTop)
        {
            ScrollToTop();
        }

        Nothing.Text = found.Count > 0 ? "" : _tool.Answer is null ? _tool.NothingFound(Search.Text.Trim()) : _nothing;
    }

    private void Search_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_tool.Answer is null)
        {
            CatchUp();
        }
        else if (Search.Text != _searched)
        {
            // The rows are about something else now.
            _asking.Cancel();
            _sections = null;
            _lines.Clear();
            Nothing.Text = "";
            _typed.Stop();
            _typed.Start();
        }
    }

    private void Layout_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.Link;
            e.DragUIOverride.Caption = "Look at this";
        }
    }

    private async void Layout_Drop(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems)
            && (await e.DataView.GetStorageItemsAsync()).FirstOrDefault() is { Path.Length: > 0 } dropped)
        {
            Search.Text = dropped.Path;
            Search.Select(Search.Text.Length, 0);
        }
    }

    /// <summary>Searches again if the text is newer than the rows. A key can come before the box tells about the last letters.</summary>
    private void CatchUp()
    {
        if (_tool.Answer is null && Search.Text != _searched)
        {
            Show();
        }
    }

    private void ScrollToTop()
    {
        if (_lines.Count > 0)
        {
            List.ScrollIntoView(_lines[0]);
        }
    }

    private void Search_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Down or VirtualKey.Enter)
        {
            CatchUp();
        }

        if (e.Key == VirtualKey.Escape && Search.Text.Length > 0)
        {
            Search.Text = "";
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Down && _lines.FirstOrDefault(line => line.Row is not null) is { } first)
        {
            // Rows that were found just now aren't there yet.
            List.UpdateLayout();
            (List.ContainerFromItem(first) as Control)?.Focus(FocusState.Keyboard);
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Enter && _lines.FirstOrDefault(line => line.Row is not null) is { Row.Main: (CopyAction or EditAction or PutAction) and var action })
        {
            Do(action);
            e.Handled = true;
        }
    }

    private void List_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (!args.InRecycleQueue)
        {
            args.ItemContainer.IsEnabled = ((ListLine)args.Item).Row is not null;
        }
    }

    /// <summary>
    /// Delete does the same as a button that ends or removes something, which asks first. Enter does the same as
    /// one that copies, pastes or opens a text, because that can't do any harm.
    /// </summary>
    private void List_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Delete
            && e.OriginalSource is ListViewItem item
            && List.ItemFromContainer(item) is ListLine { Row.Main: DoAction { Question: not null } action })
        {
            e.Handled = true;
            Ask(action, item);
        }
        else if (e.Key == VirtualKey.Enter
            && e.OriginalSource is ListViewItem row
            && List.ItemFromContainer(row) is ListLine { Row.Main: (CopyAction or EditAction or PutAction) and var main })
        {
            e.Handled = true;
            Do(main);
        }
    }

    private void Main_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender)?.Main is { } action)
        {
            Ask(action, (FrameworkElement)sender);
        }
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        if (_tool.New is { } action)
        {
            Do(action);
        }
    }

    private void More_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } row)
        {
            Menu(row).ShowAt((FrameworkElement)sender);
        }
    }

    private void List_ContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        if (RowOf(e.OriginalSource) is not { More.Count: > 0 } row)
        {
            return;
        }

        var options = new FlyoutShowOptions();
        if (e.TryGetPosition((UIElement)e.OriginalSource, out var position))
        {
            options.Position = position;
        }

        Menu(row).ShowAt((FrameworkElement)e.OriginalSource, options);
        e.Handled = true;
    }

    private ListRow? RowOf(object element) =>
        element switch
        {
            ListViewItem item => (List.ItemFromContainer(item) as ListLine)?.Row,
            FrameworkElement part => (part.DataContext as ListLine)?.Row,
            _ => null,
        };

    private MenuFlyout Menu(ListRow row)
    {
        var menu = new MenuFlyout();

        foreach (var action in row.More)
        {
            var item = new MenuFlyoutItem { Text = action.Name };
            item.Click += (_, _) => Do(action);
            menu.Items.Add(item);
        }

        return menu;
    }

    /// <summary>
    /// Asks first when the action wants that. The question keeps its row, even when the list moves on.
    /// </summary>
    private void Ask(RowAction action, FrameworkElement place)
    {
        if (action is not DoAction { Question: { } question })
        {
            Do(action);
            return;
        }

        var yes = new Button
        {
            Content = action.Name,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Style = (Style)Application.Current.Resources["AccentButtonStyle"],
        };
        var flyout = new Flyout
        {
            Placement = FlyoutPlacementMode.BottomEdgeAlignedRight,
            Content = new StackPanel
            {
                MaxWidth = 280,
                Spacing = 12,
                Children =
                {
                    new TextBlock
                    {
                        Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
                        Text = question.Title,
                        TextWrapping = TextWrapping.Wrap,
                    },
                    new TextBlock { Text = question.Message, TextWrapping = TextWrapping.Wrap },
                    yes,
                },
            },
        };
        var agreed = false;
        yes.Click += (_, _) =>
        {
            agreed = true;
            flyout.Hide();
        };
        flyout.Closed += (_, _) =>
        {
            if (agreed)
            {
                // The row may be gone in a moment, and the focus with it.
                Search.Focus(FocusState.Programmatic);
                Do(action);
            }
        };
        flyout.ShowAt(place);
    }

    private async void Do(RowAction action)
    {
        Outcome.IsOpen = false;
        var visit = _visit;

        var result = action switch
        {
            CopyAction copy => await Copy(copy.Text),
            PutAction put => await Put(put),
            OpenAction open => Open(open.Target),
            ShowAction show => Show(show),
            EditAction edit => await Write(edit),
            DoAction other => await Task.Run(() => RunSafely(other)),
            _ => null,
        };

        if (visit != _visit)
        {
            return;
        }

        if (result is not null)
        {
            Tell(result);
        }

        Read();
    }

    private static ActionResult RunSafely(DoAction action)
    {
        try
        {
            return action.Run();
        }
        catch (Exception problem)
        {
            return new ActionResult($"That didn't work. {problem.Message}", Worked: false);
        }
    }

    private void Tell(ActionResult result)
    {
        _next = result.Next;
        _hideOutcome.Stop();

        NextButton.Content = _next?.Name;
        NextButton.Visibility = ShownIfAny(_next);
        Outcome.Message = result.Message;
        Outcome.Severity = result.Worked ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
        Outcome.IsOpen = true;

        if (result.Worked)
        {
            _hideOutcome.Start();
        }
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_next is { } next)
        {
            Do(next);
        }
    }

    private async Task<ActionResult?> Write(EditAction edit)
    {
        // Two windows of this kind at once would end the app.
        if (IsWindowOpen())
        {
            return null;
        }

        var draft = edit.Start();
        var dialog = new TextDialog(draft, XamlRoot);
        await dialog.ShowAsync();
        Search.Focus(FocusState.Programmatic);
        return dialog.IsSaved ? new ActionResult(draft.Done, Worked: true) : null;
    }

    private bool IsWindowOpen() =>
        VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot).Any(popup => popup.Child is ContentDialog);

    private static ActionResult? Show(ShowAction show)
    {
        if (App.Toolbox.Arrangement.Find(show.ToolId) is { } tool)
        {
            _handed = show.Search;
            App.Toolbox.Open(tool);
        }

        return null;
    }

    private static async Task<ActionResult> Copy(string text) =>
        await ClipboardText.TrySet(text)
            ? new ActionResult("Copied.", Worked: true)
            : new ActionResult("Another app is using the clipboard right now. Try again.", Worked: false);

    private static async Task<ActionResult> Put(PutAction action) =>
        await action.Put() is { } problem ? new(problem, Worked: false)
        : new(action.IsPasted ? await Paster.Paste() ?? "Pasted." : "Copied.", Worked: true);

    private static ActionResult? Open(string target)
    {
        if (Directory.Exists(target))
        {
            return FolderWindow.Open(target) is { } wrong ? new(wrong, Worked: false) : null;
        }

        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
            return null;
        }
        catch (Win32Exception problem)
        {
            return new ActionResult($"{target} can't be opened. {problem.Message}", Worked: false);
        }
    }
}

/// <summary>Shows headings and rows differently.</summary>
public sealed partial class ListTemplates : DataTemplateSelector
{
    public DataTemplate? Section { get; set; }

    public DataTemplate? Row { get; set; }

    protected override DataTemplate? SelectTemplateCore(object item) =>
        ((ListLine)item).Row is null ? Section : Row;

    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) =>
        SelectTemplateCore(item);
}
