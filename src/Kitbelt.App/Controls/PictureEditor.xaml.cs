using System.Runtime.InteropServices.WindowsRuntime;
using Kitbelt.Core;
using Kitbelt.Native;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Windows.Storage.Pickers;

namespace Kitbelt.Controls;

/// <summary>Shows a screenshot, to copy or save it.</summary>
public sealed partial class PictureEditor : UserControl
{
    private Screenshot? _screenshot;

    public PictureEditor()
    {
        InitializeComponent();
    }

    public void Show(Screenshot? screenshot)
    {
        Visibility = screenshot is null ? Visibility.Collapsed : Visibility.Visible;

        if (screenshot == _screenshot)
        {
            return;
        }

        _screenshot = screenshot;
        ShowProblem(null);
        Picture.Source = null;

        if (screenshot is not null)
        {
            // Never larger than it was on the screen.
            Picture.MaxWidth = screenshot.Width / screenshot.Scale;
            Picture.MaxHeight = Math.Min(480, screenshot.Height / screenshot.Scale);
            Picture.Source = new WriteableBitmap(screenshot.Width, screenshot.Height);
            AutomationProperties.SetName(Picture, $"Screenshot, {screenshot.Width} × {screenshot.Height}");
            Draw();
        }
    }

    private void Draw()
    {
        var shown = (WriteableBitmap)Picture.Source;
        _screenshot!.Draw(NumberPainter.Draw).CopyTo(shown.PixelBuffer);
        shown.Invalidate();
    }

    private async void Copy_Click(object sender, RoutedEventArgs e) =>
        await Say(CopyButton, "Copy", await PictureFile.TryCopy(_screenshot!) ? "Copied" : "Try again");

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        var screenshot = _screenshot!;
        var picker = new FileSavePicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
            SuggestedFileName = $"Screenshot {DateTime.Now:yyyy-MM-dd HHmmss}",
            DefaultFileExtension = ".png",
        };
        picker.FileTypeChoices.Add("PNG picture", [".png"]);
        ShowProblem(null);

        try
        {
            if (await picker.PickSaveFileAsync() is { } file)
            {
                await PictureFile.Save(screenshot, file.Path);
                await Say(SaveButton, "Save", "Saved");
            }
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            ShowProblem($"The picture isn't saved. {problem.Message}");
        }
    }

    private void ShowProblem(string? problem)
    {
        Problem.Text = problem ?? "";
        Problem.Visibility = problem is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static async Task Say(Button button, string usual, string now)
    {
        button.Content = now;
        await Task.Delay(1500);
        button.Content = usual;
    }
}
