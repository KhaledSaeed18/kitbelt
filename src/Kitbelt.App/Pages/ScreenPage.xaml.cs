using Kitbelt.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.UI;

namespace Kitbelt.Pages;

/// <summary>The page of every tool that reads something from the screen. It shows what was picked last.</summary>
public sealed partial class ScreenPage : Page
{
    private ScreenTool _tool = null!;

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

        Note.Text = problem ?? _tool.Hint;
        Note.Visibility = problem is null && result is not null ? Visibility.Collapsed : Visibility.Visible;
        Result.Visibility = result is null ? Visibility.Collapsed : Visibility.Visible;
        Values.ItemsSource = result?.Values;
        Swatch.Visibility = result?.Color is null ? Visibility.Collapsed : Visibility.Visible;

        if (result?.Color is { } color)
        {
            Swatch.Background = new SolidColorBrush(Color.FromArgb(255, color.Red, color.Green, color.Blue));
        }
    }

    /// <summary>The same as opening the tool again.</summary>
    private void Start_Click(object sender, RoutedEventArgs e) => App.Toolbox.Open(_tool);

    private async void Copy_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.Content = ClipboardText.TrySet((string)button.Tag) ? "Copied" : "Try again";

        await Task.Delay(1500);
        button.Content = "Copy";
    }
}
