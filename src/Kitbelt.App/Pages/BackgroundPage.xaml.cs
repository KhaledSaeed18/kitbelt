using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Kitbelt.Pages;

/// <summary>The page of every tool that keeps working in the background. It shows whether it is on.</summary>
public sealed partial class BackgroundPage : Page
{
    private BackgroundTool _tool = null!;
    private IReadOnlyList<BackgroundEnd> _found = [];

    public BackgroundPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _tool = (BackgroundTool)e.Parameter;
        Header.Show(_tool);
        Options.Show(_tool);
        Ends.ItemsSource = _tool.Ends;
        Hint.Text = _tool.Hint;
        SearchPart.Visibility = _tool.Search is null ? Visibility.Collapsed : Visibility.Visible;
        SearchName.Text = _tool.Search?.Name ?? "";
        Search.PlaceholderText = _tool.Search?.Hint ?? "";
        Show();
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Background.Changed += Show;
        Show();
        FocusMainButton();
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e) => App.Toolbox.Background.Changed -= Show;

    private void Show()
    {
        var detail = App.Toolbox.Background.Describe(_tool);
        var problem = App.Toolbox.Background.Problem;

        SetText(Status, detail is null ? _tool.Off : _tool.On);
        SetText(StatusDetail, detail ?? "");
        SetText(Problem, problem ?? "");
        StatusDetail.Visibility = detail is null ? Visibility.Collapsed : Visibility.Visible;
        StopButton.Visibility = StatusDetail.Visibility;

        // With only one way to turn it on, there is nothing to change to meanwhile.
        Ends.Visibility = detail is not null && _tool.Ends.Count == 1 ? Visibility.Collapsed : Visibility.Visible;
        Problem.Visibility = problem is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Only when it is new, so screen readers don't say the same thing every few seconds.</summary>
    private static void SetText(TextBlock block, string text)
    {
        if (block.Text != text)
        {
            block.Text = text;
        }
    }

    /// <summary>Enter turns it on, or off when it is on already.</summary>
    private void FocusMainButton()
    {
        var button = StopButton.Visibility == Visibility.Visible ? StopButton : Ends.GetOrCreateElement(0) as Control;
        button?.UpdateLayout();
        button?.Focus(FocusState.Programmatic);
    }

    private void End_Click(object sender, RoutedEventArgs e) =>
        App.Toolbox.Background.Start(_tool, _tool.Ends[Ends.GetElementIndex((UIElement)sender)]);

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Background.Stop(_tool);
        // The button is gone now, and the focus would go with it.
        FocusMainButton();
    }

    private void Search_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            Find(sender.Text);
        }
    }

    private async void Find(string typed)
    {
        var search = _tool.Search!;
        IReadOnlyList<BackgroundEnd> found;

        try
        {
            found = await Task.Run(() => search.Find(typed));
        }
        catch (Exception)
        {
            // Windows didn't tell what is running this time. The next letter asks again.
            return;
        }

        // Something else may have been typed in the meantime.
        if (typed == Search.Text)
        {
            _found = found;
            Search.ItemsSource = found;
            Search.IsSuggestionListOpen = found.Count > 0;
            Nothing.Text = found.Count > 0 || string.IsNullOrWhiteSpace(typed) ? "" : search.NothingFound(typed.Trim());
        }
    }

    /// <summary>Enter takes the first one, unless another one is selected.</summary>
    private void Search_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if ((args.ChosenSuggestion as BackgroundEnd ?? _found.FirstOrDefault()) is { } end)
        {
            App.Toolbox.Background.Start(_tool, end);
            _found = [];
            sender.ItemsSource = null;
            sender.Text = "";
        }
    }
}
