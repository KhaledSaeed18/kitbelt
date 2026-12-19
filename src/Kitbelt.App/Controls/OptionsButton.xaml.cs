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
        var chosen = App.Toolbox.Options.Of(tool);
        Options.Children.Clear();

        foreach (var option in tool.Options)
        {
            var choices = new ComboBox
            {
                Header = option.Name,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                ItemsSource = option.Choices.ToArray(),
                SelectedItem = chosen[option.Id],
            };
            choices.SelectionChanged += (_, _) =>
                App.Toolbox.Options.Choose(tool, option, (string)choices.SelectedItem);
            Options.Children.Add(choices);
        }
    }
}
