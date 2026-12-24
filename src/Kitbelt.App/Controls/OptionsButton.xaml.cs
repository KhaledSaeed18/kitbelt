using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Kitbelt.Controls;

/// <summary>Everything the user can choose for a tool, behind one button.</summary>
public sealed partial class OptionsButton : UserControl
{
    private Tool? _tool;

    public OptionsButton()
    {
        InitializeComponent();
    }

    public void Show(Tool tool)
    {
        _tool = tool;
        Visibility = tool.Options.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Options_Opening(object sender, object e)
    {
        var tool = _tool!;
        Options.Children.Clear();

        foreach (var option in tool.Options)
        {
            Options.Children.Add(BoxFor(tool, option));
        }
    }

    /// <summary>What to choose for one option. A choice counts, and is kept, at once.</summary>
    public static ComboBox BoxFor(Tool tool, ToolOption option)
    {
        var choices = new ComboBox
        {
            Header = option.Name,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = option.Choices.ToArray(),
            SelectedItem = App.Toolbox.Options.Of(tool)[option.Id],
        };
        choices.SelectionChanged += (_, _) =>
            App.Toolbox.Options.Choose(tool, option, (string)choices.SelectedItem);
        return choices;
    }
}
