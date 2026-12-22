using Kitbelt.Controls;
using Kitbelt.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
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

    private TextTool _tool = null!;
    private TextResult _result = TextResult.Empty;
    private Visit _visit = new();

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
        _tool = (TextTool)e.Parameter;
        _visit = new();
        var (input, second, field) = Typed.GetValueOrDefault(_tool.Id, ("", "", ""));
        var hasSecond = _tool.SecondInputHint is not null;

        Header.Show(_tool);
        Input.Show(hasSecond ? "First" : "Input", _tool.InputHint);
        Second.Show("Second", _tool.SecondInputHint ?? "");
        Second.Visibility = hasSecond ? Visibility.Visible : Visibility.Collapsed;
        SecondInputRow.Height = new GridLength(hasSecond ? 1 : 0, GridUnitType.Star);
        Inputs.RowSpacing = hasSecond ? 16 : 0;
        Options.Show(_tool);
        AgainButton.Content = _tool.Again;
        AgainButton.Visibility = _tool.Again is null ? Visibility.Collapsed : Visibility.Visible;
        Field.Visibility = _tool.Field is null ? Visibility.Collapsed : Visibility.Visible;
        Field.PlaceholderText = _tool.Field?.Hint ?? "";
        AutomationProperties.SetName(Field, _tool.Field?.Name ?? "");

        Field.Text = field;
        Field.ClearUndoRedoHistory();
        Second.StartWith(second);
        Input.StartWith(input);
        Arrange(Boxes.ActualWidth);
        Update();

        // From one text tool to the next, the page stays on screen and isn't loaded again.
        if (IsLoaded)
        {
            Input.FocusAll();
        }
    }

    /// <summary>The page waits for the next tool, without the result of this one.</summary>
    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _visit = new();
        Show(TextResult.Empty);
    }

    /// <summary>The keyboard continues in the input, so pasting works at once.</summary>
    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Options.Changed += Update;
        Handed += TakeHanded;
        Input.FocusAll();
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Options.Changed -= Update;
        Handed -= TakeHanded;
    }

    private void Field_TextChanged(object sender, TextChangedEventArgs e) => InputChanged();

    private void InputChanged()
    {
        Typed[_tool.Id] = (Input.Text, Second.Text, Field.Text);
        Update();
    }

    /// <summary>Works in the background, and starts over when something changed in the meantime.</summary>
    private async void Update()
    {
        var visit = _visit;
        visit.IsOutdated = true;

        if (visit.IsWorking)
        {
            return;
        }

        visit.IsWorking = true;

        while (visit.IsOutdated && visit == _visit)
        {
            visit.IsOutdated = false;

            var tool = _tool;
            var input = new TextInput(Input.Text, Field.Text, App.Toolbox.Options.Of(_tool)) { Second = Second.Text };
            var result = await Task.Run(() => RunSafely(tool, input));

            if (!visit.IsOutdated && visit == _visit)
            {
                Show(result);
            }
        }

        visit.IsWorking = false;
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
            ProblemPlace.Text = problem.PlaceIn(_tool, Input.Text) ?? "";
            ProblemMessage.Text = problem.Message;
            ProblemPlace.Visibility = ShowProblem.Visibility =
                problem.IsAboutAll ? Visibility.Collapsed : Visibility.Visible;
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

    private void Again_Click(object sender, RoutedEventArgs e) => Update();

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

        var text = _result.Text.Replace("\r\n", "\n").Replace("\n", "\r\n");
        CopyButton.Content = ClipboardText.TrySet(text) ? "Copied" : "Try again";

        await Task.Delay(1500);
        CopyButton.Content = "Copy";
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
