using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Kitbelt.Controls;
using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Windows.Storage.Pickers;

namespace Kitbelt.Pages;

/// <summary>The page of every tool that makes many files out of one image.</summary>
public sealed partial class PictureSetPage : Page
{
    private PictureSetTool _tool = null!;
    private Picture? _picture;
    private PictureSet? _set;
    private Task _making = Task.CompletedTask;
    private bool _isOutdated;
    private string? _folder;

    public PictureSetPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _tool = (PictureSetTool)e.Parameter;
        Header.Show(_tool);
        Input.Show(_tool.Hint);
        Work.Visibility = Visibility.Collapsed;
        Choices.Children.Clear();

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
        _picture = null;
        Make();
        Task.Run(() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true));
    }

    private void Input_Picked(Picture picture)
    {
        _picture = picture;
        Show(null);
        Work.Visibility = Visibility.Visible;
        Make();
    }

    /// <summary>Makes the files again. While that is going on, only the newest wish waits for its turn.</summary>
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
            var (tool, picture, chosen) = (_tool, _picture, App.Toolbox.Options.Of(_tool));
            Outcome.Text = picture is null ? "" : "Working on it";
            var set = picture is null ? null : await Task.Run(() => tool.Make(picture, chosen));

            if (!_isOutdated)
            {
                Show(set);
            }
        }
    }

    private void Show(PictureSet? set)
    {
        _set = set;
        _folder = null;
        FolderButton.Visibility = Visibility.Collapsed;
        SaveButton.IsEnabled = set is not null;
        Note.Text = set?.Note ?? "";
        Note.Visibility = Note.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Outcome.Text = set is null ? "" : set.Files.Count == 1 ? "1 file" : $"{set.Files.Count} files";
        About.Text = string.Join('\n', set?.About ?? []);
        Shown.Children.Clear();

        foreach (var picture in set?.Shown ?? [])
        {
            Shown.Children.Add(AtRealSize(picture));
        }
    }

    private Image AtRealSize(Picture picture)
    {
        var scale = XamlRoot?.RasterizationScale ?? 1;
        var pixels = new WriteableBitmap(picture.Width, picture.Height);
        picture.Pixels.CopyTo(pixels.PixelBuffer);
        var image = new Image { Source = pixels, Width = picture.Width / scale, Height = picture.Height / scale };
        AutomationProperties.SetName(image, $"{picture.Width} pixels");
        return image;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        // What was chosen last may still be on its way.
        await _making;

        if (_set is not { } set)
        {
            return;
        }

        var picker = new FolderPicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
            CommitButtonText = "Save here",
        };
        Input.ShowProblem(null);

        try
        {
            if (Directory.Exists(_picture?.Folder))
            {
                picker.SuggestedStartFolder = _picture.Folder;
            }

            if (await picker.PickSingleFolderAsync() is { } place)
            {
                var folder = await Task.Run(() => PictureFile.Save(set, place.Path));

                if (set == _set)
                {
                    _folder = folder;
                    Outcome.Text = $"Saved in {folder}";
                    FolderButton.Visibility = Visibility.Visible;
                }
            }
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or COMException)
        {
            Input.ShowProblem($"The icons aren't saved. {problem.Message}");
        }
    }

    private void Folder_Click(object sender, RoutedEventArgs e) => Input.ShowProblem(FolderWindow.Open(_folder!));
}
