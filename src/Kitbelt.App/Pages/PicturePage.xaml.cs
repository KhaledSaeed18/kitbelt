using System.Runtime.InteropServices;
using Kitbelt.Controls;
using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Windows.Storage.Pickers;
using Windows.Storage.Streams;

namespace Kitbelt.Pages;

/// <summary>
/// The page of every tool that makes a file out of an image. It always has the finished result, so what it says
/// about the size is true, and saving takes no time.
/// </summary>
public sealed partial class PicturePage : Page
{
    private const double MostHeight = 360;

    private PictureTool _tool = null!;
    private Picture? _picture;
    private PictureSize? _size;
    private (PicturePlan Plan, InMemoryRandomAccessStream File)? _result;
    private Task _making = Task.CompletedTask;
    private bool _isOutdated;
    private bool _isFilling;

    public PicturePage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _tool = (PictureTool)e.Parameter;
        Header.Show(_tool);
        Input.Show(_tool.Hint);
        Work.Visibility = Visibility.Collapsed;

        while (Choices.Children.Count > 2)
        {
            Choices.Children.RemoveAt(2);
        }

        foreach (var option in _tool.Options)
        {
            var box = OptionsButton.BoxFor(_tool, option);
            box.MinWidth = 120;
            Choices.Children.Add(box);
        }
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Options.Changed += Make;
        Input.TakeFocus();
    }

    /// <summary>An image can take 200 MB, so it doesn't stay after the page is left.</summary>
    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Options.Changed -= Make;
        (_picture, _size) = (null, null);
        Preview.Source = null;
        Make();

        // Otherwise .NET keeps it until something else needs the room, and Kitbelt can be in the tray for days.
        Task.Run(() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true));
    }

    private void Input_Picked(Picture picture)
    {
        _picture = picture;
        _size = new(picture.Width, picture.Height);
        Work.Visibility = Visibility.Visible;
        Fill();
        Make();
    }

    private void Size_TextChanged(object sender, TextChangedEventArgs e)
    {
        var box = (TextBox)sender;

        // The event comes later than the change, so it has to be told apart by the text.
        if (_isFilling || _picture is not { } picture || box.Text == (box == WidthBox ? _size?.Width : _size?.Height).ToString())
        {
            return;
        }

        _size = box == WidthBox ? PictureSize.FromWidth(box.Text, picture) : PictureSize.FromHeight(box.Text, picture);
        Input.ShowProblem(_size is null ? "Type the size in pixels, such as 640, or a part, such as 50%."
            : _size.Value.IsTooLarge ? "That is too large. An image can have up to 50 million pixels."
            : null);

        if (_size is { IsTooLarge: true })
        {
            _size = null;
        }

        if (_size is not null)
        {
            Fill(box);
        }

        Make();
    }

    /// <summary>Now 50% turns into its number of pixels. What isn't a size stays, so it can be repaired.</summary>
    private void Size_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_size is not null)
        {
            Fill();
        }
    }

    /// <param name="except">The box where the user is typing.</param>
    private void Fill(TextBox? except = null)
    {
        _isFilling = true;

        if (except != WidthBox)
        {
            WidthBox.Text = _size!.Value.Width.ToString();
        }

        if (except != HeightBox)
        {
            HeightBox.Text = _size!.Value.Height.ToString();
        }

        _isFilling = false;
    }

    /// <summary>Makes the result again. While one is being made, only the newest wish waits for its turn.</summary>
    private void Make()
    {
        _isOutdated = true;

        if (_making.IsCompleted)
        {
            _making = MakeAll();
        }
    }

    private async Task MakeAll()
    {
        while (_isOutdated)
        {
            _isOutdated = false;

            if (_picture is not { } picture || _size is not { } size)
            {
                Show(null);
                continue;
            }

            var (tool, chosen) = (_tool, App.Toolbox.Options.Of(_tool));
            Outcome.Text = "Working on it";

            try
            {
                var result = await Task.Run(async () =>
                {
                    var plan = tool.Make(picture, size, chosen);
                    return (plan, await PictureFile.Write(plan));
                });

                if (_isOutdated)
                {
                    result.Item2.Dispose();
                }
                else
                {
                    await ShowPreview(result.plan, result.Item2);
                    Show(result);
                }
            }
            catch (Exception problem) when (problem is COMException or OutOfMemoryException)
            {
                Show(null);
                Input.ShowProblem($"Windows can't make this image. {problem.Message}");
            }
        }
    }

    private void Show((PicturePlan Plan, InMemoryRandomAccessStream File)? result)
    {
        _result?.File.Dispose();
        _result = result;
        SaveButton.IsEnabled = CopyButton.IsEnabled = result is not null;
        Note.Text = result?.Plan.Note ?? "";
        Note.Visibility = Note.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Outcome.Text = result is { } made ? Describe(made.Plan, (long)made.File.Size) : "";
    }

    private string Describe(PicturePlan plan, long bytes)
    {
        var format = plan.Format == PictureFormat.Jpeg ? "JPEG" : "PNG";
        var before = _picture?.FileSize is { } size ? $" instead of {ByteText.Of(size)}" : "";
        return $"{plan.Picture.Width} × {plan.Picture.Height}, {format}, {ByteText.Of(bytes)}{before}";
    }

    /// <summary>Shows the finished file itself, so what JPEG does to it can be seen. Never larger than it is.</summary>
    private async Task ShowPreview(PicturePlan plan, InMemoryRandomAccessStream file)
    {
        var scale = XamlRoot?.RasterizationScale ?? 1;
        Preview.MaxWidth = plan.Picture.Width / scale;
        Preview.MaxHeight = Math.Min(MostHeight, plan.Picture.Height / scale);

        // A photo takes 50 MB and more, and only as many pixels as fit are needed.
        var shown = new BitmapImage { DecodePixelHeight = (int)Math.Ceiling(Preview.MaxHeight * scale) };
        AutomationProperties.SetName(Preview, $"Result, {plan.Picture.Width} × {plan.Picture.Height}");
        Preview.Source = shown;
        using var copy = file.CloneStream();
        await shown.SetSourceAsync(copy);
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        // What was typed or chosen last may still be on its way.
        await _making;

        if (_result is not { } result)
        {
            return;
        }

        var ending = Path.GetExtension(result.Plan.Name);
        var picker = new FileSavePicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
            SuggestedFileName = Path.GetFileNameWithoutExtension(result.Plan.Name),
            DefaultFileExtension = ending,
        };
        picker.FileTypeChoices.Add(result.Plan.Format == PictureFormat.Jpeg ? "JPEG image" : "PNG image", [ending]);
        Input.ShowProblem(null);

        // The result can change or go while the window to save is open.
        using var file = result.File.CloneStream();

        try
        {
            if (Directory.Exists(_picture?.Folder))
            {
                picker.SuggestedFolder = _picture.Folder;
            }

            if (await picker.PickSaveFileAsync() is { } place)
            {
                await PictureFile.Save(file, place.Path);
                await Say(SaveButton, "Save", "Saved");
            }
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or COMException)
        {
            Input.ShowProblem($"The image isn't saved. {problem.Message}");
        }
    }

    private async void Copy_Click(object sender, RoutedEventArgs e)
    {
        await _making;

        if (_result is { } result)
        {
            using var file = result.File.CloneStream();
            await Say(CopyButton, "Copy", await PictureFile.TryCopy(file) ? "Copied" : "Try again");
        }
    }

    private static async Task Say(Button button, string usual, string now)
    {
        button.Content = now;
        await Task.Delay(1500);
        button.Content = usual;
    }
}
