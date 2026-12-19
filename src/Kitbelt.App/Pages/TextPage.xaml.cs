using System.Runtime.InteropServices;
using Kitbelt.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;

namespace Kitbelt.Pages;

/// <summary>The page of every tool that turns one text into another. The result follows while you type.</summary>
public sealed partial class TextPage : Page
{
    private const double NarrowWidth = 640;

    // What was typed into each tool, so it is still there after a look at another one. It is never
    // saved, because it can contain secrets.
    private static readonly Dictionary<string, (string Input, string Field)> Typed = [];

    private TextTool _tool = null!;
    private TextResult _result = TextResult.Empty;

    // The whole input, with \n at the end of each line. The box shows only the start of a huge one.
    private string _input = "";
    private bool _isInputCut;

    private bool _running;
    private bool _outdated;

    public TextPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _tool = (TextTool)e.Parameter;
        var (input, field) = Typed.GetValueOrDefault(_tool.Id, ("", ""));

        Header.Show(_tool);
        Input.PlaceholderText = _tool.InputHint;
        OptionsButton.Visibility = _tool.Options.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Field.Visibility = _tool.Field is null ? Visibility.Collapsed : Visibility.Visible;
        Field.PlaceholderText = _tool.Field?.Hint ?? "";
        AutomationProperties.SetName(Field, _tool.Field?.Name ?? "");

        Field.Text = field;
        SetInput(input);
    }

    /// <summary>The keyboard continues in the input, so pasting works at once.</summary>
    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Options.Changed += Update;
        Input.Focus(FocusState.Programmatic);
        Input.SelectAll();
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e) => App.Toolbox.Options.Changed -= Update;

    private void Input_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isInputCut)
        {
            // The text box ends lines with \r, which is just as long.
            _input = Input.Text.Replace('\r', '\n');
        }

        InputChanged();
    }

    private void Field_TextChanged(object sender, TextChangedEventArgs e) => InputChanged();

    private void InputChanged()
    {
        Typed[_tool.Id] = (_input, Field.Text);
        ClearButton.IsEnabled = _input.Length > 0;
        Update();
    }

    private void SetInput(string text)
    {
        var start = TextStart.Of(text);

        _input = text;
        _isInputCut = start.IsCut;
        Input.IsReadOnly = start.IsCut;
        Input.Text = start.Text;
        InputNote.Text = start.IsCut ? "Too long to edit here" : "";
        InputChanged();
    }

    /// <summary>Works in the background, and starts over when something changed in the meantime.</summary>
    private async void Update()
    {
        _outdated = true;

        if (_running)
        {
            return;
        }

        _running = true;

        while (_outdated)
        {
            _outdated = false;

            var input = new TextInput(_input, Field.Text, App.Toolbox.Options.Of(_tool));
            var result = await Task.Run(() => _tool.Run(input));

            if (!_outdated)
            {
                Show(result);
            }
        }

        _running = false;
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
        Problem.Visibility = result.Problem is null ? Visibility.Collapsed : Visibility.Visible;

        if (result.Problem is { } problem)
        {
            ProblemPlace.Text = Describe(problem);
            ProblemMessage.Text = problem.Message;
        }
    }

    private string Describe(TextProblem problem)
    {
        if (problem.InField)
        {
            return $"{_tool.Field!.Name}, character {problem.Position + 1}";
        }

        var before = _input.AsSpan(0, Math.Min(problem.Position, _input.Length));
        return $"Line {before.Count('\n') + 1}, character {before.Length - before.LastIndexOf('\n')}";
    }

    private void ShowProblem_Click(object sender, RoutedEventArgs e)
    {
        if (_result.Problem is not { } problem)
        {
            return;
        }

        var box = problem.InField ? Field : Input;
        var position = problem.Position;

        if (_isInputCut && !problem.InField)
        {
            // Shows the part around the mistake instead of the start.
            const int around = 1000;
            var from = Math.Max(0, position - around);
            Input.Text = _input[from..Math.Min(_input.Length, position + around)];
            position -= from;
        }

        box.Focus(FocusState.Programmatic);
        box.Select(Math.Min(position, box.Text.Length), 1);
    }

    private async void Paste_Click(object sender, RoutedEventArgs e)
    {
        Input.Focus(FocusState.Programmatic);
        Input.SelectAll();
        await Paste();
    }

    private async void Input_Paste(object sender, TextControlPasteEventArgs e)
    {
        e.Handled = true;
        await Paste();
    }

    /// <summary>Puts the copied text in place of what is selected.</summary>
    private async Task Paste()
    {
        if (await ReadClipboard() is not { } copied)
        {
            return;
        }

        var text = copied.Replace("\r\n", "\n").Replace('\r', '\n');
        var isAll = _isInputCut || Input.SelectionLength == Input.Text.Length;

        if (isAll || TextStart.Of(text).IsCut)
        {
            var (before, after) = isAll
                ? ("", "")
                : (_input[..Input.SelectionStart], _input[(Input.SelectionStart + Input.SelectionLength)..]);
            SetInput(before + text + after);
        }
        else
        {
            Input.SelectedText = text;
        }

        // Continues behind what was pasted, or shows the start when that is all there is room for.
        Input.Select(_isInputCut ? 0 : Input.SelectionStart + Input.SelectionLength, 0);
    }

    private static async Task<string?> ReadClipboard()
    {
        try
        {
            var copied = Clipboard.GetContent();
            return copied.Contains(StandardDataFormats.Text) ? await copied.GetTextAsync() : null;
        }
        catch (COMException)
        {
            // Another app is using the clipboard right now.
            return null;
        }
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        SetInput("");
        Input.Focus(FocusState.Programmatic);
    }

    private void Copy_Click(object sender, RoutedEventArgs e) => Copy();

    /// <summary>Ctrl+Shift+C copies the result. A text box would take the keys before any other way.</summary>
    private void Page_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.C && IsDown(VirtualKey.Control) && IsDown(VirtualKey.Shift))
        {
            e.Handled = true;
            Copy();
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

        var copy = new DataPackage();
        copy.SetText(_result.Text.Replace("\r\n", "\n").Replace("\n", "\r\n"));

        try
        {
            Clipboard.SetContent(copy);
            // Keeps it on the clipboard after Kitbelt is closed.
            Clipboard.Flush();
            CopyButton.Content = "Copied";
        }
        catch (COMException)
        {
            // Another app is using the clipboard right now.
            CopyButton.Content = "Try again";
        }

        await Task.Delay(1500);
        CopyButton.Content = "Copy";
    }

    private void Options_Opening(object sender, object e)
    {
        var chosen = App.Toolbox.Options.Of(_tool);
        Options.Children.Clear();

        foreach (var option in _tool.Options)
        {
            var choices = new ComboBox
            {
                Header = option.Name,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                ItemsSource = option.Choices.ToArray(),
                SelectedItem = chosen[option.Id],
            };
            choices.SelectionChanged += (_, _) =>
                App.Toolbox.Options.Choose(_tool, option, (string)choices.SelectedItem);
            Options.Children.Add(choices);
        }
    }

    private void Boxes_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var narrow = e.NewSize.Width < NarrowWidth;
        Grid.SetRow(ResultPart, narrow ? 1 : 0);
        Grid.SetColumn(ResultPart, narrow ? 0 : 1);
        SecondRow.Height = new GridLength(narrow ? 1 : 0, GridUnitType.Star);
        SecondColumn.Width = new GridLength(narrow ? 0 : 1, GridUnitType.Star);
        Boxes.RowSpacing = narrow ? 16 : 0;
        Boxes.ColumnSpacing = narrow ? 0 : 16;
    }
}
