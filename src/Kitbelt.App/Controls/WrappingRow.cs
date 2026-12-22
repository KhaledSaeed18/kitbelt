using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Kitbelt.Controls;

/// <summary>Puts things next to each other, and those that don't fit below.</summary>
public sealed partial class WrappingRow : Panel
{
    public double Spacing { get; set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(availableSize);
        }

        return Place(availableSize.Width, null);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Place(finalSize.Width, (child, place) => child.Arrange(place));
        return finalSize;
    }

    /// <returns>How much room all of them take.</returns>
    private Size Place(double width, Action<UIElement, Rect>? put)
    {
        double x = 0, y = 0, row = 0, widest = 0;

        foreach (var child in Children)
        {
            var size = child.DesiredSize;

            if (x > 0 && x + size.Width > width)
            {
                (x, y, row) = (0, y + row + Spacing, 0);
            }

            put?.Invoke(child, new Rect(x, y, size.Width, size.Height));
            widest = Math.Max(widest, x + size.Width);
            row = Math.Max(row, size.Height);
            x += size.Width + Spacing;
        }

        return new Size(widest, y + row);
    }
}
