using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Kitbelt.Controls;
using Kitbelt.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Windows.Storage.Pickers;
using Windows.System;
using Windows.UI.Core;

namespace Kitbelt.Pages;

/// <summary>The page of every tool that turns one text into another. The result follows while you type.</summary>
public sealed partial class TextPage : Page
{
    private const double NarrowWidth = 640;

    // What was typed into each tool, so it is still there after a look at another one. It is never
    // saved, because it can contain secrets.
    private static readonly Dictionary<string, (string Input, string Second, string Field)> Typed = [];

    // Somebody who types a word doesn't want a script to run for each letter.
    private static readonly TimeSpan PauseBeforeScript = TimeSpan.FromMilliseconds(300);

    // What tools do that wait to be asked. It goes on while another page is shown, and its result is there after
    // that, also until the next one.
    private static readonly Dictionary<string, AskedRun> Asked = [];

    private TextTool _tool = null!;
    private TextResult _result = TextResult.Empty;
    private Visit _visit = new();
    private CancellationTokenSource _live = new();

    public TextPage()
    {
        InitializeComponent();

        Input.TextChanged += InputChanged;
        Second.TextChanged += InputChanged;
    }

    /// <summary>Raised when a text was handed to a tool, which may be on screen already.</summary>
    private static event Action<TextTool>? Handed;

    /// <summary>Puts a text where a tool wants it, before or after its page is shown.</summary>
    public static void Hand(TextTool tool, string text)
    {
        (string Input, string Second, string Field) typed = Typed.GetValueOrDefault(tool.Id, ("", "", ""));
        Typed[tool.Id] = tool.FitsInField
            ? typed with { Field = text.Trim() }
            : typed with { Input = InputBox.WithSimpleLines(text) };
        Handed?.Invoke(tool);
    }

    private void TakeHanded(TextTool tool)
    {
        if (tool != _tool)
        {
            return;
        }

        if (tool.FitsInField)
        {
            Field.Text = Typed[tool.Id].Field;
        }
        else
        {
            Input.SetText(Typed[tool.Id].Input);
            Input.MoveToEnd();
        }
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        // The page before this one may have had an older version of a tool of the user's own.
        Open((TextTool)App.Toolbox.Arrangement.Current((TextTool)e.Parameter));

        // From one text tool to the next, the page stays on screen and isn't loaded again.
        if (IsLoaded)
        {
            Input.FocusAll();
        }
    }

    private void Open(TextTool tool)
    {
        _tool = tool;
        _visit = new();
        var (input, second, field) = Typed.GetValueOrDefault(_tool.Id, ("", "", ""));
        var hasSecond = _tool.SecondInputHint is not null;

        Header.Show(_tool);
        Input.Show(hasSecond ? "First" : "Input", _tool.InputHint);
        Second.Show("Second", _tool.SecondInputHint ?? "");
        Second.Visibility = hasSecond ? Visibility.Visible : Visibility.Collapsed;
        SecondInputRow.Height = new GridLength(hasSecond ? 1 : 0, GridUnitType.Star);
        Inputs.RowSpacing = hasSecond ? 16 : 0;
        Input.WantsPaths = Second.WantsPaths = _tool.OpensFiles;
        Options.Show(_tool);
        AgainButton.Content = _tool.RunsWhenAsked ? "Run" : _tool.Again;
        AgainButton.Visibility = AgainButton.Content is null ? Visibility.Collapsed : Visibility.Visible;
        ToolTipService.SetToolTip(AgainButton, _tool.RunsWhenAsked ? "Run it with this text (Ctrl+Enter)" : null);
        Field.PlaceholderText = _tool.Field?.Hint ?? "";
        AutomationProperties.SetName(Field, _tool.Field?.Name ?? "");

        Field.Text = field;
        Field.ClearUndoRedoHistory();
        Second.StartWith(second);
        Input.StartWith(input);
        Arrange(Boxes.ActualWidth);

        if (_tool.RunsWhenAsked)
        {
            Show(TextResult.Empty);
            ShowAsked();
        }
        else
        {
            Update();
        }
    }

    /// <summary>The page waits for the next tool, without the result of this one.</summary>
    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _visit = new();
        _live.Cancel();
        Show(TextResult.Empty);
    }

    /// <summary>The keyboard continues in the input, so pasting works at once.</summary>
    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Options.Changed += Update;
        App.Toolbox.OwnToolsChanged += TakeChanged;
        Handed += TakeHanded;
        Input.FocusAll();
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Options.Changed -= Update;
        App.Toolbox.OwnToolsChanged -= TakeChanged;
        Handed -= TakeHanded;
    }

    /// <summary>The user is writing a tool, and has just saved its file.</summary>
    private void TakeChanged()
    {
        if (_tool.Folder is not null && App.Toolbox.Arrangement.Find(_tool.Id) is TextTool changed)
        {
            Open(changed);
        }
    }

    private void Field_TextChanged(object sender, TextChangedEventArgs e) => InputChanged();

    private void InputChanged()
    {
        Typed[_tool.Id] = (Input.Text, Second.Text, Field.Text);
        ShowField();
        Update();
    }

    /// <summary>A field that only some inputs need shows up for them, and when the tool asks for it.</summary>
    private void ShowField() =>
        Field.Visibility = _tool.Field is { } field
            && (field.IsFor is null || Field.Text.Length > 0 || field.IsFor(Input.Text) || _result.Problem is { InField: true })
                ? Visibility.Visible
                : Visibility.Collapsed;

    /// <summary>Works in the background, and starts over when something changed in the meantime.</summary>
    private async void Update()
    {
        if (_tool.RunsWhenAsked)
        {
            return;
        }

        var visit = _visit;
        visit.IsOutdated = true;
        _live.Cancel();

        if (visit.IsWorking)
        {
            return;
        }

        visit.IsWorking = true;

        while (visit.IsOutdated && visit == _visit)
        {
            visit.IsOutdated = false;

            if (_tool.Folder is not null)
            {
                await Task.Delay(PauseBeforeScript);

                if (visit.IsOutdated || visit != _visit)
                {
                    continue;
                }
            }

            _live = new();
            var tool = _tool;
            var input = InputNow(_live.Token);
            var result = await WithPicture(await Task.Run(() => RunSafely(tool, input)));

            if (!visit.IsOutdated && visit == _visit)
            {
                Show(result);
            }
        }

        visit.IsWorking = false;
    }

    private TextInput InputNow(CancellationToken stop) =>
        new(Input.Text, Field.Text, App.Toolbox.Options.Of(_tool)) { Second = Second.Text, Stop = stop };

    /// <summary>Runs a tool that waits to be asked, or stops it when it runs already.</summary>
    private void RunOrStop()
    {
        if (Asked.GetValueOrDefault(_tool.Id) is { Result.IsCompleted: false } running)
        {
            running.Stop.Cancel();
            return;
        }

        var tool = _tool;
        var stop = new CancellationTokenSource();
        var input = InputNow(stop.Token);
        Asked[tool.Id] = new(Task.Run(() => RunSafely(tool, input)), stop);
        ShowAsked();
    }

    /// <summary>Shows what a tool did that waits to be asked, or that it still runs.</summary>
    private async void ShowAsked()
    {
        if (Asked.GetValueOrDefault(_tool.Id) is not { } run)
        {
            return;
        }

        var visit = _visit;

        if (!run.Result.IsCompleted)
        {
            Show(new TextResult("") { Note = "Running" });
            AgainButton.Content = "Stop";
        }

        var result = await run.Result;

        if (visit == _visit && Asked.GetValueOrDefault(_tool.Id) == run)
        {
            AgainButton.Content = "Run";
            Show(result);
        }
    }

    /// <summary>A mistake in one tool must not end Kitbelt, with everything that was typed into the others.</summary>
    private static TextResult RunSafely(TextTool tool, TextInput input)
    {
        try
        {
            return tool.Run(input);
        }
        catch (Exception mistake)
        {
            return new TextResult("")
            {
                Problem = new($"{tool.Name} can't handle this. {mistake.Message}", 0) { IsAboutAll = true },
            };
        }
    }

    /// <summary>Reads the image that a tool has found.</summary>
    private static async Task<TextResult> WithPicture(TextResult result)
    {
        if (result.PictureFile is not { } file)
        {
            return result;
        }

        try
        {
            var picture = await Task.Run(() => PictureReader.Read(file.Bytes, "Image"));
            return result with { Picture = picture, Note = $"{picture.Width} × {picture.Height}" };
        }
        catch (PictureException problem)
        {
            return new("") { Problem = new(problem.Message, 0) { IsAboutAll = true } };
        }
    }

    private void Show(TextResult result)
    {
        var start = TextStart.Of(result.Text);

        _result = result;
        Result.TextWrapping = _tool.KeepLines && !start.HasLongLines ? TextWrapping.NoWrap : TextWrapping.Wrap;
        Result.Text = start.Text;
        Note.Text = start.IsCut ? "Shows only the start" : result.Note ?? "";
        ToolTipService.SetToolTip(
            Note,
            start.IsCut ? "The result is too long to show here. Copy takes all of it." : null);
        CopyButton.IsEnabled = result.Text.Length > 0;
        ShowPicture(result);
        ShowPage(result);
        Problem.Visibility = result.Problem is null ? Visibility.Collapsed : Visibility.Visible;

        ShowField();

        if (result.Problem is { } problem)
        {
            ProblemPlace.Text = problem.PlaceIn(_tool, Input.Text) ?? "";
            ProblemMessage.Text = problem.Message;
            ProblemPlace.Visibility = ShowProblem.Visibility =
                problem.IsAboutAll ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>In place of the text, with its headings and lists.</summary>
    private void ShowPage(TextResult result)
    {
        if (result.Page is not { } page)
        {
            ResultPage.Visibility = Visibility.Collapsed;
            ResultPage.Clear();
            return;
        }

        Result.Text = "";
        Result.Visibility = Visibility.Collapsed;
        ResultPage.Visibility = Visibility.Visible;
        var isWhole = ResultPage.Show(page);
        Note.Text = isWhole ? result.Note ?? "" : "Shows only the start";
        ToolTipService.SetToolTip(Note, isWhole ? null : "The result is too long to show here. Copy takes all of it.");
    }

    /// <summary>In place of the text, and never larger than it is.</summary>
    private void ShowPicture(TextResult result)
    {
        var picture = result.Picture;
        ResultPicture.Visibility = SaveButton.Visibility = picture is null ? Visibility.Collapsed : Visibility.Visible;
        Result.Visibility = picture is null ? Visibility.Visible : Visibility.Collapsed;

        if (picture is null)
        {
            ResultPicture.Source = null;
            return;
        }

        var scale = XamlRoot?.RasterizationScale ?? 1;
        var pixels = new WriteableBitmap(picture.Width, picture.Height);
        picture.Pixels.CopyTo(pixels.PixelBuffer);
        ResultPicture.Source = pixels;
        ResultPicture.MaxWidth = picture.Width / scale;
        AutomationProperties.SetName(ResultPicture, $"{picture.Name}, {result.Note}");
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_result is not { Picture: { } picture } result)
        {
            return;
        }

        // An image that was found is saved as it was, byte for byte.
        var ending = result.PictureFile?.Ending ?? ".png";
        var picker = new FileSavePicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
            SuggestedFileName = picture.Name,
            DefaultFileExtension = ending,
        };
        picker.FileTypeChoices.Add($"{ending[1..].ToUpperInvariant()} image", [ending]);

        try
        {
            if (await picker.PickSaveFileAsync() is { } place)
            {
                using var file = result.PictureFile is { } found
                    ? new MemoryStream(found.Bytes).AsRandomAccessStream()
                    : await PictureFile.Write(new PicturePlan(picture, PictureFormat.Png, 1, picture.Name));
                await PictureFile.Save(file, place.Path);
                await Say(SaveButton, "Save", "Saved");
            }
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or COMException)
        {
            Note.Text = "The image isn't saved";
            ToolTipService.SetToolTip(Note, problem.Message);
        }
    }

    private void ShowProblem_Click(object sender, RoutedEventArgs e)
    {
        if (_result.Problem is not { } problem)
        {
            return;
        }

        if (problem.InField)
        {
            Field.Focus(FocusState.Programmatic);
            Field.Select(Math.Min(problem.Position, Field.Text.Length), 1);
        }
        else
        {
            Input.ShowPlace(problem.Position);
        }
    }

    /// <summary>A box of one line would keep only the first line of a key, so the others go behind it.</summary>
    private async void Field_Paste(object sender, TextControlPasteEventArgs e)
    {
        e.Handled = true;
        var visit = _visit;

        if (await ClipboardText.Get() is { } copied && visit == _visit)
        {
            Field.SelectedText = copied.Trim().ReplaceLineEndings(" ");
            Field.Select(Field.SelectionStart + Field.SelectionLength, 0);
        }
    }

    private void Copy_Click(object sender, RoutedEventArgs e) => Copy();

    private void Again_Click(object sender, RoutedEventArgs e)
    {
        if (_tool.RunsWhenAsked)
        {
            RunOrStop();
        }
        else
        {
            Update();
        }
    }

    /// <summary>
    /// Ctrl+Shift+C copies the result, and Ctrl+Enter runs a tool that waits for it. A text box would take the keys
    /// before any other way.
    /// </summary>
    private void Page_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.C && IsDown(VirtualKey.Control) && IsDown(VirtualKey.Shift))
        {
            e.Handled = true;
            Copy();
        }
        else if (e.Key == VirtualKey.Enter && IsDown(VirtualKey.Control) && _tool.RunsWhenAsked)
        {
            e.Handled = true;

            // Held down, it would run and stop again and again.
            if (!e.KeyStatus.WasKeyDown && Asked.GetValueOrDefault(_tool.Id) is not { Result.IsCompleted: false })
            {
                RunOrStop();
            }
        }
    }

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private async void Copy()
    {
        if (_result.Text.Length == 0)
        {
            return;
        }

        await Say(CopyButton, "Copy", await TryCopy(_result) ? "Copied" : "Try again");
    }

    private async Task<bool> TryCopy(TextResult result)
    {
        if (result.Picture is { } picture)
        {
            using var file = await PictureFile.Write(new PicturePlan(picture, PictureFormat.Png, 1, picture.Name));
            return await PictureFile.TryCopy(file);
        }

        var text = result.Text.Replace("\r\n", "\n").Replace("\n", "\r\n");
        return await ClipboardText.TrySet(text, isRemembered: !_tool.IsSecret);
    }

    private static async Task Say(Button button, string usual, string now)
    {
        button.Content = now;
        await Task.Delay(1500);
        button.Content = usual;
    }

    private void Boxes_SizeChanged(object sender, SizeChangedEventArgs e) => Arrange(e.NewSize.Width);

    /// <summary>Puts the result next to the input, or below it when there is little room.</summary>
    private void Arrange(double width)
    {
        var narrow = width < NarrowWidth;
        Grid.SetRow(ResultPart, narrow ? 1 : 0);
        Grid.SetColumn(ResultPart, narrow ? 0 : 1);
        FirstRow.Height = new GridLength(narrow && _tool.SecondInputHint is not null ? 2 : 1, GridUnitType.Star);
        SecondRow.Height = new GridLength(narrow ? 1 : 0, GridUnitType.Star);
        SecondColumn.Width = new GridLength(narrow ? 0 : 1, GridUnitType.Star);
        Boxes.RowSpacing = narrow ? 16 : 0;
        Boxes.ColumnSpacing = narrow ? 0 : 16;
    }
}

/// <summary>One run of a tool that waits to be asked.</summary>
internal sealed record AskedRun(Task<TextResult> Result, CancellationTokenSource Stop);
