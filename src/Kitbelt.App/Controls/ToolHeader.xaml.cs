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
    }

    public void Show(Tool tool)
    {
        _tool = tool;
        ToolName.Text = tool.Name;
        Description.Text = tool.Description;
        ShowPin(App.Toolbox.Home.IsPinned(tool));
    }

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
