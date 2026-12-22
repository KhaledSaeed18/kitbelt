using Kitbelt.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;

namespace Kitbelt.Controls;

/// <summary>Tools as tiles, in as many columns as fit. Home and the group pages both use it.</summary>
public sealed partial class ToolTiles : UserControl
{
    public const double TileHeight = 72;
    public const double Gap = 8;

    private const double MinTileWidth = 236;

    // How far the mouse moves before it is a drag and not a click.
    private const double DragDistance = 6;

    private readonly PointerEventHandler _moved;
    private Tool? _dragged;
    private Point? _pressedAt;

    public ToolTiles()
    {
        InitializeComponent();
        _moved = Tile_PointerMoved;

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

    /// <summary>Whether the user can put them in another order, as on the home page.</summary>
    public bool CanReorder { get; set; }

    /// <summary>How many tiles fit next to each other.</summary>
    public static int Columns(double width) => Math.Max(1, (int)((width + Gap) / (MinTileWidth + Gap)));

    private Tool ToolOf(object tile) => Tools[Tiles.GetElementIndex((UIElement)tile)];

    private void Tile_Click(object sender, RoutedEventArgs e) => App.Toolbox.Open(ToolOf(sender));

    private void Tiles_ElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        args.Element.AllowDrop = CanReorder;

        // A pressed button marks the event as handled. The same tile can come by more than once.
        args.Element.RemoveHandler(PointerMovedEvent, _moved);

        if (CanReorder)
        {
            args.Element.AddHandler(PointerMovedEvent, _moved, handledEventsToo: true);
        }
    }

    /// <summary>A button keeps the mouse for its click, so Windows never starts dragging it by itself.</summary>
    private async void Tile_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var tile = (Button)sender;
        var point = e.GetCurrentPoint(tile);

        if (!CanReorder || point.PointerDeviceType != PointerDeviceType.Mouse || !tile.IsPressed)
        {
            _pressedAt = null;
            return;
        }

        var start = _pressedAt ??= point.Position;

        if (Math.Abs(point.Position.X - start.X) + Math.Abs(point.Position.Y - start.Y) < DragDistance)
        {
            return;
        }

        _pressedAt = null;
        tile.ReleasePointerCaptures();
        await tile.StartDragAsync(point);
        _dragged = null;
    }

    private void Tile_DragStarting(UIElement sender, DragStartingEventArgs args)
    {
        _dragged = ToolOf(sender);
        args.AllowedOperations = DataPackageOperation.Move;
    }

    private void Tile_DragOver(object sender, DragEventArgs e)
    {
        // Something else can be dragged here too, such as a file.
        if (_dragged is not null)
        {
            e.AcceptedOperation = DataPackageOperation.Move;
            e.DragUIOverride.Caption = "Move here";
        }
    }

    private void Tile_Drop(object sender, DragEventArgs e)
    {
        if (_dragged is { } tool)
        {
            App.Toolbox.Home.Move(tool, ToolOf(sender));
        }
    }

    /// <summary>The same as dragging it one tile, for the keyboard.</summary>
    private MenuFlyoutItem MoveItem(string text, Tool tool, int index)
    {
        var item = new MenuFlyoutItem { Text = text, IsEnabled = index >= 0 && index < Tools.Count };
        item.Click += (_, _) =>
        {
            App.Toolbox.Home.Move(tool, Tools[index]);
            FocusTile(tool);
        };

        return item;
    }

    /// <summary>After a change the tiles are new, and the focus would be on another tool.</summary>
    private void FocusTile(Tool tool)
    {
        UpdateLayout();

        if (Tools.ToList().IndexOf(tool) is >= 0 and var index)
        {
            (Tiles.TryGetElement(index) as Control)?.Focus(FocusState.Programmatic);
        }
    }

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

        var customize = new MenuFlyoutItem { Icon = new SymbolIcon(Symbol.Edit), Text = "Customize…" };
        customize.Click += async (_, _) =>
        {
            await new ToolDialog(tool) { XamlRoot = XamlRoot }.ShowAsync();
            FocusTile(tool);
        };

        var menu = new MenuFlyout { Items = { pin } };

        if (CanReorder && Tools.Count > 1)
        {
            var index = Tiles.GetElementIndex(sender);
            menu.Items.Add(MoveItem("Move back", tool, index - 1));
            menu.Items.Add(MoveItem("Move forward", tool, index + 1));
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(customize);

        if (tool.Folder is { } folder)
        {
            var open = new MenuFlyoutItem { Icon = new SymbolIcon(Symbol.Folder), Text = "Open folder" };
            open.Click += (_, _) => FolderWindow.Open(folder);
            menu.Items.Add(open);
        }

        menu.ShowAt(sender, options);
        e.Handled = true;
    }
}
