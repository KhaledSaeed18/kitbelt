using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace Kitbelt.Controls;

/// <summary>A box for a text of any length, with buttons to paste and to clear it.</summary>
public sealed partial class InputBox : UserControl
{
    // The whole text, with \n at the end of each line. The box shows only the start of a huge one.
    private string _text = "";
    private bool _isCut;

    // What the box made of the text. It turns rare line ends into usual ones, which would change a hash.
    private string? _shown;

    // Counts the texts it started with, so that a slow paste doesn't end up in the next one.
    private int _starts;

    public InputBox()
    {
        InitializeComponent();
    }

    /// <summary>Raised after every change, by the user or by the page, but not by <see cref="StartWith"/>.</summary>
    public event Action? TextChanged;

    public string Text => _text;

    /// <summary>Whether a file that is dropped or pasted shows up as its path, and not as the text in it.</summary>
    public bool WantsPaths { get; set; }

    public static string WithSimpleLines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

    public void Show(string name, string hint)
    {
        Label.Text = name;
        Box.PlaceholderText = hint;
    }

    /// <summary>Begins with a text, without a way back to what was there for another tool.</summary>
    public void StartWith(string text)
    {
        _starts++;
        Set(text, canUndo: false);
        Box.ClearUndoRedoHistory();
    }

    public void SetText(string text)
    {
        Set(text, canUndo: IsLoaded);
        TextChanged?.Invoke();
    }

    private void Set(string text, bool canUndo)
    {
        var start = TextStart.Of(text);

        _text = text;
        _isCut = start.IsCut;
        Box.IsReadOnly = start.IsCut;

        if (canUndo && !start.IsCut)
        {
            // Written like something typed, so Ctrl+Z brings back what was there.
            Box.SelectAll();
            Box.SelectedText = start.Text;
        }
        else
        {
            Box.Text = start.Text;
        }

        _shown = Box.Text;
        Note.Text = start.IsCut ? "Too long to edit here" : "";
        ClearButton.IsEnabled = text.Length > 0;
    }

    public void FocusAll()
    {
        Box.Focus(FocusState.Programmatic);
        Box.SelectAll();
    }

    /// <summary>Continues at the end, or at the start when that is all there is room for.</summary>
    public void MoveToEnd() => Box.Select(_isCut ? 0 : Box.Text.Length, 0);

    /// <summary>Selects one character, and shows the part around it when the text is too long for the box.</summary>
    public void ShowPlace(int position)
    {
        if (_isCut)
        {
            const int around = 1000;
            var from = Math.Max(0, position - around);
            Box.Text = _text[from..Math.Min(_text.Length, position + around)];
            position -= from;
        }

        Box.Focus(FocusState.Programmatic);
        Box.Select(Math.Min(position, Box.Text.Length), 1);
    }

    private void Box_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isCut && Box.Text != _shown)
        {
            _shown = null;
            // The text box ends lines with \r, which is just as long.
            _text = Box.Text.Replace('\r', '\n');
        }

        if (!_isCut)
        {
            // What was wrong with a file doesn't matter any more.
            Note.Text = "";
        }

        ClearButton.IsEnabled = _text.Length > 0;
        TextChanged?.Invoke();
    }

    private async void Paste_Click(object sender, RoutedEventArgs e)
    {
        FocusAll();
        await Paste();
    }

    private async void Box_Paste(object sender, TextControlPasteEventArgs e)
    {
        e.Handled = true;
        await Paste();
    }

    /// <summary>Puts the copied text in place of what is selected.</summary>
    private async Task Paste()
    {
        var starts = _starts;

        var (copied, isFile) = (await ClipboardText.Get(), false);

        // What was copied in Explorer.
        if (copied is null && starts == _starts)
        {
            (copied, isFile) = (await Read(TextFromFile.Copied()), true);
        }

        if (copied is null || starts != _starts)
        {
            return;
        }

        if (isFile)
        {
            SetText(WithSimpleLines(copied));
            MoveToEnd();
            return;
        }

        var text = WithSimpleLines(copied);
        var isAll = _isCut || Box.SelectionLength == Box.Text.Length;

        if (isAll || TextStart.Of(text).IsCut)
        {
            var (before, after) = isAll
                ? ("", "")
                : (_text[..Box.SelectionStart], _text[(Box.SelectionStart + Box.SelectionLength)..]);
            SetText(before + text + after);
        }
        else
        {
            Box.SelectedText = text;
        }

        // Continues behind what was pasted, or shows the start when that is all there is room for.
        Box.Select(_isCut ? 0 : Box.SelectionStart + Box.SelectionLength, 0);
    }

    private void Files_DragOver(object sender, DragEventArgs e)
    {
        if (TextFromFile.IsIn(e.DataView))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.Handled = true;
        }
    }

    private async void Files_Drop(object sender, DragEventArgs e)
    {
        // The app it comes from keeps it only until this is over.
        var wait = e.GetDeferral();
        var starts = _starts;

        if (await Read(e.DataView) is { } text && starts == _starts)
        {
            SetText(WithSimpleLines(text));
            FocusAll();
            MoveToEnd();
        }

        wait.Complete();
    }

    /// <returns>Null when there is no text. The note then says why.</returns>
    private async Task<string?> Read(DataPackageView? data)
    {
        if (data is null || !TextFromFile.IsIn(data))
        {
            return null;
        }

        var starts = _starts;
        var (text, problem) = await TextFromFile.Read(data, WantsPaths);

        if (problem is not null && starts == _starts)
        {
            Note.Text = problem;
        }

        return text;
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        SetText("");
        Box.Focus(FocusState.Programmatic);
    }
}
