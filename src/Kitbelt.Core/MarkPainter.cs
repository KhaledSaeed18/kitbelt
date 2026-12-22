namespace Kitbelt.Core;

/// <summary>Draws marks into the pixels of a screenshot, with smooth edges.</summary>
/// <param name="scale">How large to draw, 1 for a screen with 100% scaling.</param>
/// <param name="digits">
/// Gives a square with a number in the middle, of the size that it is asked for: line after line, and for each
/// pixel how much of it the digits cover, up to 255.
/// </param>
internal sealed class MarkPainter(byte[] pixels, int width, int height, double scale, Func<int, int, byte[]> digits)
{
    // White can be read on it, and the white edge keeps it visible on red.
    internal static readonly Rgb Color = new(209, 36, 47);
    private static readonly Rgb White = new(255, 255, 255);

    private double Edge => 2 * scale;

    public void Draw(ScreenshotMark mark, int number)
    {
        switch (mark)
        {
            case ArrowMark arrow:
                Draw(arrow);
                break;
            case NumberMark circle:
                Draw(circle, number);
                break;
            case HideMark hide:
                Hide(hide.Area);
                break;
        }
    }

    private void Draw(ArrowMark arrow)
    {
        double x = arrow.ToX - arrow.FromX, y = arrow.ToY - arrow.FromY;
        var length = Math.Sqrt((x * x) + (y * y));

        if (length < 1)
        {
            return;
        }

        (x, y) = (x / length, y / length);

        // A short arrow gets a smaller head, or else it would be nothing but head.
        var size = Math.Min(1, length / (28 * scale)) * scale;
        double head = 18 * size, side = 10 * size, line = 2.5 * size;

        Fill(
            Math.Min(arrow.FromX, arrow.ToX) - side, Math.Min(arrow.FromY, arrow.ToY) - side,
            Math.Max(arrow.FromX, arrow.ToX) + side, Math.Max(arrow.FromY, arrow.ToY) + side,
            (atX, atY) =>
            {
                // Seen from the start: how far along the arrow, and how far away from its middle.
                double fromX = atX - arrow.FromX, fromY = atY - arrow.FromY;
                var along = (fromX * x) + (fromY * y);
                var away = Math.Abs((fromX * y) - (fromY * x));

                return Math.Min(ToLine(along, away, length - head, line), ToHead(along, away, length, head, side));
            },
            atY =>
            {
                // A long arrow across the picture is almost nowhere, so only the part of the line near it is looked at.
                var near = side + (2 * (Edge + 1));
                var fromY = atY - arrow.FromY;
                double one = ((fromY * x) - near) / y, other = ((fromY * x) + near) / y;

                return y == 0 ? (0, width) : (arrow.FromX + Math.Min(one, other), arrow.FromX + Math.Max(one, other));
            });
    }

    private static double ToLine(double along, double away, double end, double half)
    {
        var past = along - Math.Clamp(along, 0, end);
        return Math.Sqrt((past * past) + (away * away)) - half;
    }

    /// <summary>How far it is to the triangle at the tip. Less than 0 is inside.</summary>
    private static double ToHead(double along, double away, double length, double head, double side)
    {
        var back = length - head - along;
        var slope = Math.Sqrt((head * head) + (side * side));
        var toSide = (((along - length) * side) + (away * head)) / slope;

        return Math.Max(back, toSide);
    }

    private void Draw(NumberMark mark, int number)
    {
        var radius = 13 * scale;
        Fill(
            mark.X - radius, mark.Y - radius, mark.X + radius, mark.Y + radius,
            (x, y) => Math.Sqrt(((x - mark.X) * (x - mark.X)) + ((y - mark.Y) * (y - mark.Y))) - radius);

        var size = (int)(2 * radius);
        var covered = digits(number, size);

        for (var at = 0; at < covered.Length; at++)
        {
            Mix(mark.X - (size / 2) + (at % size), mark.Y - (size / 2) + (at / size), White, covered[at] / 255.0);
        }
    }

    /// <param name="distance">How far a place is from the shape. Less than 0 is inside.</param>
    /// <param name="across">Between which places the shape is at a height, for one that leaves most of its area empty.</param>
    private void Fill(
        double left, double top, double right, double bottom, Func<double, double, double> distance,
        Func<double, (double From, double To)>? across = null)
    {
        var around = Edge + 1;

        for (var y = Math.Max(0, (int)(top - around)); y <= Math.Min(height - 1, bottom + around); y++)
        {
            var (from, to) = across?.Invoke(y) ?? (left, right);
            var last = Math.Min(width - 1, Math.Min(right, to) + around);

            for (var x = (int)Math.Max(0, Math.Max(left, from) - around); x <= last; x++)
            {
                var away = distance(x, y);
                Mix(x, y, White, 0.5 + Edge - away);
                Mix(x, y, Color, 0.5 - away);
            }
        }
    }

    /// <summary>
    /// Blurred or pixelated letters can be worked out again. So the only thing that is kept is the average
    /// color of the whole area. The pattern on it comes from the place alone, and only shows that something was hidden.
    /// </summary>
    private void Hide(ScreenArea area)
    {
        int left = Math.Max(0, area.Left), top = Math.Max(0, area.Top);
        int right = Math.Min(width, area.Right), bottom = Math.Min(height, area.Bottom);

        if (left >= right || top >= bottom)
        {
            return;
        }

        long blue = 0, green = 0, red = 0, count = (long)(right - left) * (bottom - top);

        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                var at = At(x, y);
                (blue, green, red) = (blue + pixels[at], green + pixels[at + 1], red + pixels[at + 2]);
            }
        }

        var average = new Rgb((byte)(red / count), (byte)(green / count), (byte)(blue / count));
        var block = Math.Max(1, (int)(8 * scale));
        var other = Rgb.Contrast(average, White) > 4.5 ? White : new Rgb(0, 0, 0);

        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                int column = (x - left) / block, row = (y - top) / block;
                Set(x, y, average.Mix(other, 0.05 * (((column * 7) + (row * 13) + (column * row * 3)) % 5)));
            }
        }
    }

    private void Mix(int x, int y, Rgb color, double part)
    {
        if (part <= 0 || x < 0 || y < 0 || x >= width || y >= height)
        {
            return;
        }

        var at = At(x, y);
        Set(x, y, new Rgb(pixels[at + 2], pixels[at + 1], pixels[at]).Mix(color, Math.Min(1, part)));
    }

    private void Set(int x, int y, Rgb color)
    {
        var at = At(x, y);
        (pixels[at], pixels[at + 1], pixels[at + 2]) = (color.Blue, color.Green, color.Red);
    }

    private int At(int x, int y) => ((y * width) + x) * Screenshot.Bytes;
}
