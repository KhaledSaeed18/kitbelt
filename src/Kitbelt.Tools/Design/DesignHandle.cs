using Kitbelt.Core;
using Kitbelt.Tools.OnTop;

namespace Kitbelt.Tools.Design;

/// <summary>What the user takes to move the design, because clicks go through the design itself.</summary>
internal sealed class DesignHandle(DesignOverlay overlay) : OnTopWindow("Kitbelt.Design handle", "Kitbelt design handle")
{
    private DesignPlace? _from;
    private (int X, int Y) _pressedAt;
    private bool _hasMoved;

    public bool IsDragging => _from is not null;

    protected override int Pointer
    {
        get
        {
            const int allDirections = 32646;
            return allDirections;
        }
    }

    private string Label => $"{(overlay.IsHidden ? "Show" : "Hide")}   {overlay.Place}";

    public void Place(DesktopScreen screen)
    {
        // Wide enough for the letters of Segoe UI at this size.
        var width = (int)Math.Round(((Label.Length * 6.2) + 12) * screen.Scale);
        Place(Handle, overlay.Place.HandleFor(width, (int)Math.Round(20 * screen.Scale), screen.Free));
        Repaint();
    }

    protected override void Paint(nint context)
    {
        const uint white = 0xFFFFFF;
        var scale = overlay.Screen.Scale;
        var (width, height) = ((int)Math.Round(((Label.Length * 6.2) + 12) * scale), (int)Math.Round(20 * scale));

        using var canvas = new Canvas(context, width, height, scale);
        canvas.Fill(0, 0, width, height, MarkColor);
        canvas.Write(Label, (width - canvas.WidthOf(Label)) / 2, (int)Math.Round(2 * scale), white);
    }

    protected override void Press(int x, int y)
    {
        _from = overlay.Place;
        _pressedAt = PointerPlace();
        _hasMoved = false;
        Hold();
    }

    protected override void Move(int x, int y)
    {
        if (_from is not { } from)
        {
            return;
        }

        var (nowX, nowY) = PointerPlace();
        var (across, down) = (nowX - _pressedAt.X, nowY - _pressedAt.Y);

        // A hand always moves a little while it clicks.
        _hasMoved |= Math.Max(Math.Abs(across), Math.Abs(down)) >= 3 * overlay.Screen.Scale;

        if (_hasMoved)
        {
            overlay.MoveTo(new(from.X + across, from.Y + down));
        }
    }

    protected override void Release()
    {
        if (_from is null)
        {
            return;
        }

        _from = null;
        LetGo();

        if (_hasMoved)
        {
            overlay.Keep();
        }
        else
        {
            overlay.Switch();
        }
    }

    protected override void Lose()
    {
        if (_from is not null)
        {
            _from = null;
            overlay.Keep();
        }
    }
}
