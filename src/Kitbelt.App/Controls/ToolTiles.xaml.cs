using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace Kitbelt.Controls;

/// <summary>Tools as tiles, in as many columns as fit. Home and the group pages both use it.</summary>
public sealed partial class ToolTiles : UserControl
{
    public const double TileHeight = 72;
    public const double Gap = 8;

    private const double MinTileWidth = 236;

    public ToolTiles()
    {
        InitializeComponent();

        Tiles.Layout = new UniformGridLayout
        {
            ItemsStretch = UniformGridLayoutItemsStretch.Fill,
            MinColumnSpacing = Gap,
            MinItemHeight = TileHeight,
            MinItemWidth = MinTileWidth,
            MinRowSpacing = Gap,
        };
    }

    public IReadOnlyList<Tool> Tools
    {
        get => (IReadOnlyList<Tool>)Tiles.ItemsSource;
        set => Tiles.ItemsSource = value;
    }

    /// <summary>How many tiles fit next to each other.</summary>
    public static int Columns(double width) => Math.Max(1, (int)((width + Gap) / (MinTileWidth + Gap)));

    private Tool ToolOf(object tile) => Tools[Tiles.GetElementIndex((UIElement)tile)];

    private void Tile_Click(object sender, RoutedEventArgs e) => App.Toolbox.Open(ToolOf(sender));

    private void Tile_ContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        var tool = ToolOf(sender);
        var pinned = App.Toolbox.Home.IsPinned(tool);
        var pin = new MenuFlyoutItem
        {
            Icon = new SymbolIcon(pinned ? Symbol.UnPin : Symbol.Pin),
            Text = pinned ? "Unpin from home" : "Pin to home",
        };
        pin.Click += (_, _) => App.Toolbox.Home.SetPinned(tool, !pinned);

        var options = new FlyoutShowOptions();
        if (e.TryGetPosition(sender, out var position))
        {
            options.Position = position;
        }

        new MenuFlyout { Items = { pin } }.ShowAt(sender, options);
        e.Handled = true;
    }
}
