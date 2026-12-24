using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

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
        TextPart.Visibility = _tool.Text is null ? Visibility.Collapsed : Visibility.Visible;
        TextName.Text = _tool.Text?.Name ?? "";
        Kept.PlaceholderText = _tool.Text?.Hint ?? "";
        ShowKept();
        Body.AllowDrop = _tool.Picture is not null;
        PicturePart.Visibility = _tool.Picture is null ? Visibility.Collapsed : Visibility.Visible;
        PictureName.Text = _tool.Picture?.Name ?? "";
        Show();
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Background.Changed += Show;
        _tool.Text?.Changed += Text_Changed;
        Show();
        ShowKept();
        FocusMainButton();
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Background.Changed -= Show;
        _tool.Text?.Changed -= Text_Changed;
    }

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
        var needsPicture = _tool.Picture is { Value: null };
        Ends.Visibility = needsPicture || (detail is not null && _tool.Ends.Count == 1) ? Visibility.Collapsed : Visibility.Visible;
        SetText(PictureDetail, _tool.Picture?.Value is { } picture
            ? $"{picture.Name}, {picture.Width} × {picture.Height}"
            : _tool.Picture?.Hint ?? "");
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
        var button = _tool.Picture is { Value: null } ? OpenPicture
            : StopButton.Visibility == Visibility.Visible ? StopButton
            : Ends.GetOrCreateElement(0) as Control;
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

    /// <summary>The tool changes it from its own thread, such as when a guide was dragged.</summary>
    private void Text_Changed() => DispatcherQueue.TryEnqueue(ShowKept);

    private void ShowKept()
    {
        Kept.Text = _tool.Text?.Value ?? "";
        Mistake.Text = "";
    }

    private void Kept_LostFocus(object sender, RoutedEventArgs e) => UseKept();

    private void Kept_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            UseKept();
        }
    }

    /// <summary>With a mistake, the text stays in the box, so it can be repaired.</summary>
    private void UseKept()
    {
        if (_tool.Text?.Use(Kept.Text) is { } mistake)
        {
            Mistake.Text = mistake;
        }
        else
        {
            ShowKept();
        }
    }

    private async void OpenPicture_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
        };

        foreach (var ending in PictureReader.Endings)
        {
            picker.FileTypeFilter.Add(ending);
        }

        await Use(async () => await picker.PickSingleFileAsync() is { } file ? await PictureReader.Open(file.Path) : null);
    }

    private async void PastePicture_Click(object sender, RoutedEventArgs e) =>
        await Use(() => PictureReader.Read(Clipboard.GetContent(), "Pasted image"));

    private void Body_DragOver(object sender, DragEventArgs e) =>
        e.AcceptedOperation = PictureReader.CanRead(e.DataView) ? DataPackageOperation.Copy : DataPackageOperation.None;

    private async void Body_Drop(object sender, DragEventArgs e)
    {
        // The app it comes from keeps it only until this is over.
        var wait = e.GetDeferral();
        await Use(() => PictureReader.Read(e.DataView, "Dropped image"));
        wait.Complete();
    }

    /// <summary>Shows the image at once, because that is what it was chosen for.</summary>
    private async Task Use(Func<Task<Picture?>> read)
    {
        var tool = _tool;

        try
        {
            if (await read() is { } picture)
            {
                tool.Picture!.Use(picture);

                if (!App.Toolbox.Background.On.Contains(tool))
                {
                    App.Toolbox.Background.Start(tool, tool.Ends[0]);
                }

                Show();
            }
        }
        catch (PictureException mistake)
        {
            PictureDetail.Text = mistake.Message;
        }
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
