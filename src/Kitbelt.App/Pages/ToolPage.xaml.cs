using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Kitbelt.Pages;

/// <summary>One tool. For now it shows the name and what the tool does.</summary>
public sealed partial class ToolPage : Page
{
    private Tool? _tool;

    public ToolPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _tool = (Tool)e.Parameter;

        AutomationProperties.SetName(this, _tool.Name);
        ToolName.Text = _tool.Name;
        Description.Text = _tool.Description;
        ShowPin(App.Toolbox.Home.IsPinned(_tool));
    }

    /// <summary>The keyboard continues in the tool, wherever it was opened from.</summary>
    private void Page_Loaded(object sender, RoutedEventArgs e) => Focus(FocusState.Programmatic);

    private void Pin_Click(object sender, RoutedEventArgs e)
    {
        var pinned = !App.Toolbox.Home.IsPinned(_tool!);
        App.Toolbox.Home.SetPinned(_tool!, pinned);
        ShowPin(pinned);
    }

    private void ShowPin(bool pinned)
    {
        PinIcon.Glyph = pinned ? "\uE77A" : "\uE718";
        PinText.Text = pinned ? "Unpin from home" : "Pin to home";
        AutomationProperties.SetName(Pin, PinText.Text);
    }
}
