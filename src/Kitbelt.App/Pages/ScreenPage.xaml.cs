using Kitbelt.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.UI;

namespace Kitbelt.Pages;

/// <summary>The page of every tool that reads something from the screen. It shows what was picked last.</summary>
public sealed partial class ScreenPage : Page
{
    private ScreenTool _tool = null!;
    private bool _isTyped;

    public ScreenPage()
    {
        InitializeComponent();
    }

    public static string NameOfCopy(string name) => $"Copy {name}";

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _tool = (ScreenTool)e.Parameter;
        Header.Show(_tool);
        Options.Show(_tool);
        StartButton.Content = _tool.Start;
        Typed.Text = "";
        Typed.PlaceholderText = _tool.Typing?.Hint ?? "";
        AutomationProperties.SetName(Typed, Typed.PlaceholderText);
        TypedPart.Visibility = _tool.Typing is null ? Visibility.Collapsed : Visibility.Visible;
        Show();
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Screen.Changed += Show;
        Show();

        // Opened from another app, the window stays behind it. The focus would bring it to the front.
        var window = InputActivationListener.GetForWindowId(XamlRoot.ContentIslandEnvironment.AppWindowId);
        if (window.State != InputActivationState.Deactivated)
        {
            StartButton.Focus(FocusState.Programmatic);
        }
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e) => App.Toolbox.Screen.Changed -= Show;

    private void Show()
    {
        var result = App.Toolbox.Screen.LastOf(_tool);
        var problem = App.Toolbox.Screen.Problem;

        if (!_isTyped)
        {
            // Otherwise it would look as if the result were about these colors.
            Typed.Text = "";
        }

        var isUnclear = _tool.Typing is { } typing && Typed.Text.Trim().Length > 0 && typing.Read(Typed.Text) is null;

        Note.Text = problem ?? (isUnclear ? _tool.Typing!.Unclear : result?.Problem ?? _tool.Hint);
        Note.Visibility = problem is null && result is { Problem: null } && !isUnclear ? Visibility.Collapsed : Visibility.Visible;
        Result.Visibility = isUnclear || result is null or { Problem: not null } or { Screenshot: not null } ? Visibility.Collapsed : Visibility.Visible;
        Editor.Show(result?.Screenshot);
        Values.ItemsSource = result?.Values;
        Swatch.Visibility = result?.Color is null ? Visibility.Collapsed : Visibility.Visible;

        LongPart.Visibility = result is { IsLong: true } ? Visibility.Visible : Visibility.Collapsed;
        LongText.Text = result is { IsLong: true } ? result.Text : "";
        CopyLong.Tag = LongPart.Visibility == Visibility.Visible ? result!.Text.Replace("\n", "\r\n") : "";
        Sample.Visibility = result?.TextColor is null ? Visibility.Collapsed : Visibility.Visible;

        if (result?.Color is { } color)
        {
            Swatch.Background = Brush(color);
        }

        if (result?.TextColor is { } text)
        {
            Sample.Foreground = Brush(text);
        }
    }

    private static SolidColorBrush Brush(Rgb color) => new(Color.FromArgb(255, color.Red, color.Green, color.Blue));

    private void Typed_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_tool.Typing is not { } typing)
        {
            return;
        }

        _isTyped = true;

        if (typing.Read(Typed.Text) is { } result)
        {
            App.Toolbox.Screen.Show(_tool, result);
        }
        else
        {
            Show();
        }

        _isTyped = false;
    }

    /// <summary>The same as opening the tool again.</summary>
    private void Start_Click(object sender, RoutedEventArgs e) => App.Toolbox.Open(_tool);

    private async void Copy_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.Content = await ClipboardText.TrySet((string)button.Tag) ? "Copied" : "Try again";

        await Task.Delay(1500);
        button.Content = "Copy";
    }
}
