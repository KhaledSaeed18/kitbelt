using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;

namespace Kitbelt.Controls;

/// <summary>Takes an image from a file, from the clipboard or dropped on the page, and says which one it is.</summary>
public sealed partial class PictureInput : UserControl
{
    public PictureInput()
    {
        InitializeComponent();
    }

    public event Action<Picture>? Picked;

    /// <param name="hint">What it takes, shown until there is an image.</param>
    public void Show(string hint)
    {
        About.Text = hint;
        ShowProblem(null);
    }

    public void TakeFocus() => OpenButton.Focus(FocusState.Programmatic);

    public void ShowProblem(string? problem)
    {
        Problem.Text = problem ?? "";
        Problem.Visibility = problem is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>For the page around it, because an image can be dropped anywhere on it.</summary>
    public void DragOverPage(object sender, DragEventArgs e) =>
        e.AcceptedOperation = PictureReader.CanRead(e.DataView) ? DataPackageOperation.Copy : DataPackageOperation.None;

    public async void DropOnPage(object sender, DragEventArgs e)
    {
        // The app it comes from keeps it only until this is over.
        var wait = e.GetDeferral();
        await Use(() => PictureReader.Read(e.DataView, "Dropped image"));
        wait.Complete();
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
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

    private async void Paste_Click(object sender, RoutedEventArgs e) =>
        await Use(() => PictureReader.Read(Clipboard.GetContent(), "Pasted image"));

    /// <summary>With a mistake, the image before stays.</summary>
    private async Task Use(Func<Task<Picture?>> read)
    {
        ShowProblem(null);

        try
        {
            if (await read() is { } picture && IsLoaded)
            {
                About.Text = $"{picture.Name}, {picture.Width} × {picture.Height}"
                    + (picture.FileSize is { } bytes ? $", {ByteText.Of(bytes)}" : "");
                Picked?.Invoke(picture);
            }
        }
        catch (PictureException mistake)
        {
            ShowProblem(mistake.Message);
        }
    }
}
