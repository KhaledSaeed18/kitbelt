using System.Runtime.InteropServices.WindowsRuntime;
using Kitbelt.Core;
using Kitbelt.Native;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Windows.Storage.Pickers;

namespace Kitbelt.Controls;

/// <summary>Shows a screenshot, to draw on it, copy it or save it.</summary>
public sealed partial class PictureEditor : UserControl
{
    private Screenshot? _screenshot;
    private (int X, int Y)? _start;
    private ScreenshotMark? _next;
    private bool _isDrawing;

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
        (_start, _next) = (null, null);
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
        _screenshot!.Draw(NumberPainter.Draw, _next).CopyTo(shown.PixelBuffer);
        shown.Invalidate();
        UndoButton.IsEnabled = _screenshot.Marks.Count > 0;
    }

    /// <summary>The pointer can move more often than a large picture can be drawn.</summary>
    private void DrawSoon()
    {
        if (_isDrawing)
        {
            return;
        }

        _isDrawing = DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            _isDrawing = false;

            if (_screenshot is not null)
            {
                Draw();
            }
        });
    }

    /// <summary>Always one of the three, so a click on the chosen one changes nothing.</summary>
    private void Mark_Click(object sender, RoutedEventArgs e)
    {
        ArrowButton.IsChecked = ReferenceEquals(sender, ArrowButton);
        NumberButton.IsChecked = ReferenceEquals(sender, NumberButton);
        HideButton.IsChecked = ReferenceEquals(sender, HideButton);
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        _screenshot!.Undo();
        Draw();
    }

    private void Picture_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.GetCurrentPoint(Picture).Properties.IsLeftButtonPressed && Picture.CapturePointer(e.Pointer))
        {
            _start = PixelAt(e);
            _next = MarkTo(_start.Value);
            DrawSoon();
            e.Handled = true;
        }
    }

    private void Picture_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_start is not null)
        {
            _next = MarkTo(PixelAt(e));
            DrawSoon();
        }
    }

    private void Picture_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_start is not null && MarkTo(PixelAt(e)) is { } mark)
        {
            _screenshot!.Add(mark);
        }

        Picture.ReleasePointerCapture(e.Pointer);
    }

    /// <summary>Also comes after the button was released.</summary>
    private void Picture_PointerLost(object sender, PointerRoutedEventArgs e)
    {
        (_start, _next) = (null, null);
        DrawSoon();
    }

    /// <summary>The picture may be shown smaller than it is.</summary>
    private (int X, int Y) PixelAt(PointerRoutedEventArgs e)
    {
        var place = e.GetCurrentPoint(Picture).Position;
        return (
            Math.Clamp((int)(place.X / Picture.ActualWidth * _screenshot!.Width), 0, _screenshot.Width - 1),
            Math.Clamp((int)(place.Y / Picture.ActualHeight * _screenshot.Height), 0, _screenshot.Height - 1));
    }

    /// <summary>Null for a click where only a drag makes sense.</summary>
    private ScreenshotMark? MarkTo((int X, int Y) end)
    {
        const int leastDrag = 4;
        var start = _start!.Value;

        if (NumberButton.IsChecked == true)
        {
            return new NumberMark(end.X, end.Y);
        }

        if (Math.Max(Math.Abs(end.X - start.X), Math.Abs(end.Y - start.Y)) < leastDrag)
        {
            return null;
        }

        return HideButton.IsChecked == true
            ? new HideMark(ScreenArea.Between(start.X, start.Y, end.X, end.Y))
            : new ArrowMark(start.X, start.Y, end.X, end.Y);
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
