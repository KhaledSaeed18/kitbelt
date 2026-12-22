using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Kitbelt.Pages;

/// <summary>All tools of one group, in short sections.</summary>
public sealed partial class GroupPage : Page
{
    // Where each group was left, so going back from a tool returns to the same spot.
    private static readonly Dictionary<ToolGroup, double> LeftAt = [];

    private ToolGroup? _group;

    public GroupPage()
    {
        InitializeComponent();

        Loaded += (_, _) => App.Toolbox.Arranged += ShowTools;
        Unloaded += (_, _) => App.Toolbox.Arranged -= ShowTools;
    }

    public static Visibility WhenNamed(string? section) =>
        section is null ? Visibility.Collapsed : Visibility.Visible;

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _group = (ToolGroup)e.Parameter;
        GroupName.Text = _group.Name;
        ShowTools();

        if (_group == ToolGroups.Mine)
        {
            EmptyText.Text = "Nothing here yet. New tool under Settings makes one from a script.";
        }

        if (e.NavigationMode == NavigationMode.Back && LeftAt.TryGetValue(_group, out var offset))
        {
            Loaded += (_, _) =>
            {
                UpdateLayout();
                Scroller.ChangeView(null, offset, null, disableAnimation: true);
            };
        }
    }

    private void ShowTools()
    {
        var sections = App.Toolbox.Catalog.SectionsIn(_group!);
        Sections.ItemsSource = sections;
        EmptyText.Visibility = sections.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    protected override void OnNavigatingFrom(NavigatingCancelEventArgs e)
    {
        if (_group is not null)
        {
            LeftAt[_group] = Scroller.VerticalOffset;
        }
    }
}
