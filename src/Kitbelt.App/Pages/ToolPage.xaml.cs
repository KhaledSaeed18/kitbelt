using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Kitbelt.Pages;

/// <summary>A tool without a page of its own. It shows the name and what the tool does.</summary>
public sealed partial class ToolPage : Page
{
    public ToolPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        var tool = (Tool)e.Parameter;
        AutomationProperties.SetName(this, tool.Name);
        Header.Show(tool);
    }

    /// <summary>The keyboard continues in the tool, wherever it was opened from.</summary>
    private void Page_Loaded(object sender, RoutedEventArgs e) => Focus(FocusState.Programmatic);
}
