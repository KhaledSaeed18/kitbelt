using System.Runtime.InteropServices;
using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;

namespace Kitbelt.Pages;

/// <summary>
/// The page that gives files other names. It stays as it is while another page is shown, so the last time can
/// still be taken back.
/// </summary>
public sealed partial class RenamePage : Page
{
    private RenameTool _tool = null!;
    private IReadOnlyList<string> _files = [];
    private RenamePlan _plan = new([]);
    private (IReadOnlyList<NewName> Names, string Find, string Replace)? _undo;
    private bool _isOutdated;
    private Task _planning = Task.CompletedTask;

    private bool _isRunning;

    // What just happened, until something else is typed. The page empties and fills the boxes too.
    private string? _outcome;
    private (string Find, string Replace) _typed = ("", "");

    public RenamePage()
    {
        InitializeComponent();
    }

    public static Visibility ShownIf(bool isShown) => isShown ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility ShownIfAny(string? text) => ShownIf(text is not null);

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _tool = (RenameTool)e.Parameter;
        Header.Show(_tool);
        Options.Show(_tool);
        About.Text = _tool.About;
        Name(Find, _tool.Find);
        Name(Replace, _tool.Replace);

        static void Name(TextBox box, TextField field)
        {
            box.Header = field.Name;
            box.PlaceholderText = field.Hint;
            AutomationProperties.SetName(box, field.Name);
        }
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Options.Changed += Plan;

        (_files.Count == 0 ? FilesButton : (Control)Find).Focus(FocusState.Programmatic);

        // Files may be gone by now.
        Plan();
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e) => App.Toolbox.Options.Changed -= Plan;

    private async void Files_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker(XamlRoot.ContentIslandEnvironment.AppWindowId);
        picker.FileTypeFilter.Add("*");
        await Take(async () => [.. (await picker.PickMultipleFilesAsync()).Select(file => file.Path)]);
    }

    private async void Folder_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker(XamlRoot.ContentIslandEnvironment.AppWindowId);
        await Take(async () => await picker.PickSingleFolderAsync() is { } folder ? [folder.Path] : []);
    }

    /// <summary>What was copied in Explorer.</summary>
    private async void Paste_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs e)
    {
        e.Handled = true;
        await Paste();
    }

    /// <summary>A box has nothing to do with files, and would leave them out.</summary>
    private async void Box_Paste(object sender, TextControlPasteEventArgs e)
    {
        if (HasFiles())
        {
            e.Handled = true;
            await Paste();
        }
    }

    private static bool HasFiles()
    {
        try
        {
            return Clipboard.GetContent().Contains(StandardDataFormats.StorageItems);
        }
        catch (COMException)
        {
            // Another app has the clipboard right now.
            return false;
        }
    }

    private Task Paste() => Take(async () => HasFiles() ? await PathsIn(Clipboard.GetContent()) : []);

    private static async Task<string[]> PathsIn(DataPackageView data) =>
        [.. (await data.GetStorageItemsAsync()).Select(item => item.Path).Where(path => path.Length > 0)];

    private void Body_DragOver(object sender, DragEventArgs e) =>
        e.AcceptedOperation = e.DataView.Contains(StandardDataFormats.StorageItems) ? DataPackageOperation.Link : DataPackageOperation.None;

    private async void Body_Drop(object sender, DragEventArgs e)
    {
        // The app it comes from keeps it only until this is over.
        var wait = e.GetDeferral();
        await Take(() => PathsIn(e.DataView));
        wait.Complete();
    }

    /// <summary>Without any files, such as after Cancel, those from before stay.</summary>
    private async Task Take(Func<Task<string[]>> choose)
    {
        try
        {
            var paths = await choose();

            if (paths.Length == 0)
            {
                return;
            }

            var tool = _tool;
            var files = await Task.Run(() => tool.FilesIn(paths));
            _outcome = files.Count == 0 ? "There are no files in it." : null;
            Use(files);

            if (files.Count > 0)
            {
                await FocusWhenShown(() => Find);
            }
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or COMException)
        {
            _outcome = $"The files can't be read. {problem.Message}";
            Show();
        }
    }

    private void Use(IReadOnlyList<string> files)
    {
        _files = files;
        Plan();
    }

    private void Box_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_typed != (Find.Text, Replace.Text))
        {
            _typed = (Find.Text, Replace.Text);
            _outcome = null;
            Plan();
        }
    }

    /// <summary>Works out the names again. While that is going on, only the newest wish waits for its turn.</summary>
    private void Plan()
    {
        _isOutdated = true;

        // In the middle of it, files seem to be gone. It plans again when they are all there.
        if (_planning.IsCompleted && !_isRunning)
        {
            _planning = PlanAll();
        }
    }

    private async Task PlanAll()
    {
        while (_isOutdated)
        {
            _isOutdated = false;
            var (tool, files) = (_tool, _files);
            var (find, replace, chosen) = (Find.Text, Replace.Text, App.Toolbox.Options.Of(tool));

            var plan = await Task.Run(() =>
            {
                var there = files.Where(File.Exists).ToArray();
                return tool.Plan(new(there, find, replace, chosen));
            });

            if (!_isOutdated)
            {
                _plan = plan;
                _files = [.. plan.Names.Select(name => name.Path)];
                Show();
            }
        }
    }

    private void Show()
    {
        var count = _files.Count;
        var folders = _files.Select(Path.GetDirectoryName).Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToArray();

        Chosen.Text = count == 0 ? _tool.Hint
            : $"{CountOf(count)} in {(folders.Length == 1 ? folders[0] : "several folders")}";
        Boxes.Visibility = Names.Visibility = ShownIf(count > 0);
        Names.ItemsSource = _plan.Names;
        Status.Text = _outcome ?? DescribePlan();
        Doing.Visibility = ShownIf(count > 0 || Status.Text.Length > 0);
        RenameButton.Visibility = ShownIf(count > 0);
        RenameButton.IsEnabled = _plan.CanRun;
        UndoButton.Visibility = ShownIf(_undo is not null);
    }

    private string DescribePlan() =>
        _files.Count == 0 ? ""
        : _plan.Problem is { } problem ? problem
        : _plan.Wrong > 0 ? $"{CountOf(_plan.Wrong)} can't have the new name"
        : _plan.Changed == 0 ? "No name changes"
        : $"{CountOf(_plan.Changed)} will get a new name";

    private static string CountOf(int files) => files == 1 ? "1 file" : $"{files:N0} files";

    private async void Rename_Click(object sender, RoutedEventArgs e)
    {
        // What was typed last may still be on its way.
        await _planning;

        if (!_plan.CanRun || _isRunning)
        {
            return;
        }

        var (find, replace) = _typed;

        if (await Run(_plan.Names) is { } undo)
        {
            _undo = (undo, find, replace);
            _outcome = $"{CountOf(undo.Count)} renamed";

            // With the same text again, {name} and {date} would be put in front a second time.
            Type("", "");
        }

        Plan();
        await FocusWhenShown(() => UndoButton.Visibility == Visibility.Visible ? UndoButton : Find);
    }

    private async void Undo_Click(object sender, RoutedEventArgs e)
    {
        await _planning;

        if (_undo is not { } undo || _isRunning)
        {
            return;
        }

        if (await Run(undo.Names) is { } done)
        {
            _undo = null;
            _outcome = $"{CountOf(done.Count)} got the old name back";
            Type(undo.Find, undo.Replace);
        }

        Plan();
        await FocusWhenShown(() => Find);
    }

    /// <summary>What a plan brings along, such as the boxes, can't have the focus before.</summary>
    private async Task FocusWhenShown(Func<Control> choose)
    {
        await _planning;
        UpdateLayout();
        choose().Focus(FocusState.Programmatic);
    }

    private void Type(string find, string replace)
    {
        _typed = (find, replace);
        Find.Text = find;
        Replace.Text = replace;
    }

    /// <summary>Goes on with the files under their new names.</summary>
    /// <returns>What takes it back, or null when nothing was renamed.</returns>
    private async Task<IReadOnlyList<NewName>?> Run(IReadOnlyList<NewName> names)
    {
        var tool = _tool;
        _isRunning = true;
        var result = await Task.Run(() => tool.Run(names));
        _isRunning = false;

        if (result.Problem is not null)
        {
            _outcome = result.Problem;
            return null;
        }

        var moved = result.Undo.ToDictionary(name => name.NewPath, name => name.Path, StringComparer.OrdinalIgnoreCase);
        _files = [.. _files.Select(file => moved.GetValueOrDefault(file, file))];
        return result.Undo;
    }
}
