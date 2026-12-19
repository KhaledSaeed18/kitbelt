using Kitbelt.Controls;
using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Kitbelt.Pages;

/// <summary>The pinned tools, then as many of the last used ones as fit without scrolling.</summary>
public sealed partial class HomePage : Page
{
    // The page title, and a heading with the space around it.
    private const double TitleHeight = 36;
    private const double HeadingHeight = 16 + 20 + 8;

    private readonly HomeTools _home = App.Toolbox.Home;

    public HomePage()
    {
        InitializeComponent();

        Loaded += (_, _) => _home.Changed += ShowTools;
        Unloaded += (_, _) => _home.Changed -= ShowTools;
    }

    private void Page_SizeChanged(object sender, SizeChangedEventArgs e) => ShowTools();

    private void ShowTools()
    {
        var pinned = _home.Pinned;
        var recent = _home.Recent;
        var any = pinned.Count + recent.Count > 0;

        var columns = ToolTiles.Columns(ActualWidth - Parts.Padding.Left - Parts.Padding.Right);
        var free = ActualHeight - Parts.Padding.Top - Parts.Padding.Bottom - TitleHeight;

        if (pinned.Count > 0)
        {
            var rows = (pinned.Count + columns - 1) / columns;
            free -= HeadingHeight + (rows * (ToolTiles.TileHeight + ToolTiles.Gap)) - ToolTiles.Gap;
        }

        var freeRows = (int)((free - HeadingHeight + ToolTiles.Gap) / (ToolTiles.TileHeight + ToolTiles.Gap));
        recent = recent.Take(Math.Max(0, freeRows) * columns).ToArray();

        PinnedTiles.Tools = pinned.ToArray();
        RecentTiles.Tools = recent;

        var keys = App.Toolbox.Shortcut is { } shortcut ? $"{shortcut} in any app" : "Ctrl+K";
        EmptyText.Text = $"Press {keys} and type a few letters to open a tool, or pick a group from the menu. "
            + "The tools you pin and the ones you used last stay on this page.";

        Show(Empty, !any);
        Show(Filled, any);
        Show(PinnedPart, pinned.Count > 0);
        Show(RecentPart, recent.Count > 0);
    }

    private static void Show(UIElement part, bool visible) =>
        part.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
}
