using System.Globalization;
using Kitbelt.Tools.OnTop;

namespace Kitbelt.Tools.Rulers;

/// <summary>One ruler, at the top or at the left edge of a screen. A click on it places a guide.</summary>
internal sealed class RulerWindow : OnTopWindow
{
    private const uint Background = 0x202020;
    private const uint Foreground = 0xE0E0E0;
    private const uint PointerColor = 0x606060;

    private readonly RulerOverlay _overlay;
    private readonly DesktopScreen _screen;
    private readonly RulerLayout _layout;
    private readonly bool _isTop;
    private readonly int _number;

    // The first pixel of the screen that is on the ruler, and the one after the last.
    private readonly int _from;
    private readonly int _to;

    private int? _pointer;
    private Guide? _dragged;
    private Guide[] _others = [];
    private int _pressedAt;
    private bool _isNew;
    private bool _hasMoved;

    public RulerWindow(RulerOverlay overlay, DesktopScreen screen, bool isTop, int number)
        : base("Kitbelt.Ruler", "Kitbelt ruler")
    {
        _overlay = overlay;
        _screen = screen;
        _isTop = isTop;
        _number = number;
        _layout = new(screen.Scale);

        // The corner belongs to the ruler at the top.
        var (area, free) = (screen.Area, screen.Free);
        _from = isTop ? free.Left - area.Left : free.Top - area.Top + _layout.Thickness;
        _to = isTop ? free.Left + free.Width - area.Left : free.Top + free.Height - area.Top;

        Place(Handle, isTop
            ? new(free.Left, free.Top, free.Width, _layout.Thickness)
            : new(free.Left, free.Top + _layout.Thickness, _layout.Thickness, _to - _from));
    }

    public bool IsDragging => _dragged is not null;

    protected override int Pointer
    {
        get
        {
            const int leftRight = 32644;
            const int upDown = 32645;
            return _isTop ? leftRight : upDown;
        }
    }

    protected override void Press(int x, int y)
    {
        var along = Along(x, y);
        _pressedAt = along;
        _hasMoved = false;

        var guides = MyGuides();
        var found = _layout.Find([.. guides.Select(FlagOf)], along);
        _isNew = found < 0;

        if (_isNew && _overlay.Guides.Count >= Guide.Most)
        {
            return;
        }

        var dragged = _isNew ? At(along) : guides[found];
        _others = [.. _overlay.Guides.Where(guide => _isNew || guide != dragged)];
        _dragged = dragged;
        Hold();
        _overlay.Show([.. _others, dragged]);
    }

    protected override void Move(int x, int y)
    {
        var along = Along(x, y);

        if (_dragged is { } dragged)
        {
            _hasMoved |= _isNew || _layout.IsDragged(_pressedAt, along);

            // A guide that was taken at its number doesn't jump to the pointer.
            if (_hasMoved)
            {
                var moved = At(_isNew ? along : dragged.At + along - _pressedAt);
                _pressedAt = _isNew ? along : _pressedAt + moved.At - dragged.At;
                _dragged = moved;
                _overlay.Show([.. _others, moved]);
            }

            return;
        }

        _pointer = along;
        WatchLeaving();
        Repaint();
    }

    protected override void Release()
    {
        if (!IsDragging)
        {
            return;
        }

        _dragged = null;
        LetGo();

        if (!_isNew && !_hasMoved)
        {
            _overlay.Show(_others);
        }

        _overlay.Keep();
    }

    protected override void Lose()
    {
        if (IsDragging)
        {
            _dragged = null;
            _overlay.Keep();
        }
    }

    protected override void Leave()
    {
        _pointer = null;
        Repaint();
    }

    protected override void Paint(nint context)
    {
        int length = _to - _from, thick = _layout.Thickness;

        // On the left the numbers are turned, because four digits don't fit across.
        using var canvas = new Canvas(
            context, _isTop ? length : thick, _isTop ? thick : length, _screen.Scale, isTurned: !_isTop);
        Fill(canvas, _from, _to, 0, thick, Background);
        var line = Math.Max(1, (int)_screen.Scale);

        foreach (var tick in _layout.Ticks(_from, _to))
        {
            Fill(canvas, tick.At, tick.At + 1, (int)(thick * (1 - tick.Part)), thick, Foreground);

            if (tick.HasNumber)
            {
                Write(canvas, tick.At, tick.At + (2 * line), Foreground);
            }
        }

        if (_pointer is { } pointer && _dragged is null)
        {
            Paint(canvas, pointer, PointerColor);
        }

        foreach (var guide in MyGuides())
        {
            Paint(canvas, guide.At, MarkColor);
        }

        if (_dragged is { } dragged)
        {
            Paint(canvas, dragged.At, MarkColor);
        }
    }

    /// <summary>While a button is held, the pointer can also be outside, before the start.</summary>
    private int Along(int x, int y) => _from + (_isTop ? x : y);

    private Guide At(int along) => new(_number, _isTop, Math.Clamp(along, 0, (_isTop ? _screen.Area.Width : _screen.Area.Height) - 1));

    private Guide[] MyGuides() =>
        [.. _overlay.Guides.Where(guide => guide.Screen == _number && guide.IsUpright == _isTop).OrderBy(guide => guide.At)];

    private Flag FlagOf(Guide guide) => FlagOf(guide.At);

    private Flag FlagOf(int at)
    {
        // Wide enough for the digits of Segoe UI at this size.
        var digits = at.ToString(CultureInfo.InvariantCulture).Length;
        return RulerLayout.FlagFor(at, (int)Math.Round(((digits * 6.5) + 5) * _screen.Scale), _to);
    }

    /// <summary>The number of a guide or of the pointer.</summary>
    private void Paint(Canvas canvas, int at, uint color)
    {
        const uint white = 0xFFFFFF;
        var flag = FlagOf(at);
        Fill(canvas, flag.Start, flag.End, 0, _layout.Thickness, color);
        Write(canvas, at, flag.Start + (int)Math.Round(3 * _screen.Scale), white);
    }

    private void Fill(Canvas canvas, int from, int to, int inside, int outside, uint color)
    {
        var (start, end) = (from - _from, to - _from);

        if (_isTop)
        {
            canvas.Fill(start, inside, end, outside, color);
        }
        else
        {
            canvas.Fill(inside, start, outside, end, color);
        }
    }

    private void Write(Canvas canvas, int number, int start, uint color)
    {
        var text = number.ToString(CultureInfo.InvariantCulture);
        var edge = (int)Math.Round(2 * _screen.Scale);

        // Turned letters go up from where they start.
        var (x, y) = _isTop ? (start - _from, edge) : (edge, start - _from + canvas.WidthOf(text));
        canvas.Write(text, x, y, color);
    }
}
