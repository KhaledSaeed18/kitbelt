using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Kitbelt.Controls;

/// <summary>The top of every tool: its name, what it does and the button to pin it.</summary>
public sealed partial class ToolHeader : UserControl
{
    private Tool? _tool;

    public ToolHeader()
    {
        InitializeComponent();

        // The settings file can be edited while the page is open.
        Loaded += (_, _) => App.Toolbox.Home.Changed += ShowPin;
        Unloaded += (_, _) => App.Toolbox.Home.Changed -= ShowPin;
    }

    public void Show(Tool tool)
    {
        _tool = tool;
        ToolName.Text = tool.Name;
        Description.Text = tool.Description;
        ShowPin();
    }

    private void Pin_Click(object sender, RoutedEventArgs e)
    {
        App.Toolbox.Home.SetPinned(_tool!, !App.Toolbox.Home.IsPinned(_tool!));
        ShowPin();
    }

    private void ShowPin()
    {
        var pinned = App.Toolbox.Home.IsPinned(_tool!);
        PinIcon.Glyph = pinned ? "\uE77A" : "\uE718";
        PinText.Text = pinned ? "Unpin from home" : "Pin to home";
        AutomationProperties.SetName(Pin, PinText.Text);
    }
}
