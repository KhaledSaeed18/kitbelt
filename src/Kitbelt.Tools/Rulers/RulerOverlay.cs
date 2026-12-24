using Kitbelt.Core;
using Kitbelt.Tools.OnTop;

namespace Kitbelt.Tools.Rulers;

/// <summary>
/// Puts the rulers and the guides on all screens. Every guide is a window of its own, one pixel wide, that
/// clicks go through, so nothing covers the whole screen.
/// </summary>
internal sealed class RulerOverlay : OnTopThread
{
    private readonly BackgroundText _text;
    private readonly bool _hasRulers;
    private readonly Dictionary<Guide, nint> _lines = [];
    private readonly List<RulerWindow> _rulers = [];
    private IReadOnlyList<DesktopScreen> _screens = [];

    public RulerOverlay(BackgroundText text, bool hasRulers)
    {
        _text = text;
        _hasRulers = hasRulers;
        Guides = Guide.Read(text.Value);
        Start("Rulers");
        _text.Changed += Tell;
    }

    /// <summary>All guides. While one is dragged, it is already where the pointer is.</summary>
    public IReadOnlyList<Guide> Guides { get; private set; }

    /// <summary>The rulers come last, so their numbers are above the lines.</summary>
    protected override IEnumerable<nint> Windows => _lines.Values.Concat(_rulers.Select(ruler => ruler.Handle));

    protected override bool IsDragging => _rulers.Any(ruler => ruler.IsDragging);

    public override void Dispose()
    {
        _text.Changed -= Tell;
        base.Dispose();
    }

    /// <summary>Shows the guides somewhere else, and doesn't keep that yet.</summary>
    public void Show(IReadOnlyList<Guide> guides)
    {
        Guides = guides;
        ShowLines();

        foreach (var ruler in _rulers)
        {
            ruler.Repaint();
        }
    }

    public void Keep()
    {
        // Two at the same place are one now.
        Show(Guides.Distinct().ToArray());
        _text.Use(Guide.Write(Guides));
    }

    protected override void Update() => Show(Guide.Read(_text.Value));

    protected override void Open(IReadOnlyList<DesktopScreen> screens)
    {
        _screens = screens;
        ShowLines();

        foreach (var (index, screen) in _hasRulers ? screens.Index() : [])
        {
            _rulers.Add(new(this, screen, isTop: true, index + 1));
            _rulers.Add(new(this, screen, isTop: false, index + 1));
        }
    }

    protected override void Close()
    {
        base.Close();
        _lines.Clear();
        _rulers.Clear();
    }

    private void ShowLines()
    {
        // A line that isn't needed any more becomes the one that is, so nothing flickers while one is dragged.
        var spare = new Stack<nint>();

        foreach (var (guide, window) in _lines.ToArray())
        {
            if (!Guides.Contains(guide))
            {
                _lines.Remove(guide);
                spare.Push(window);
            }
        }

        foreach (var guide in Guides)
        {
            if (!_lines.ContainsKey(guide) && PlaceOf(guide) is { } place)
            {
                var window = _lines[guide] = spare.Count > 0 ? spare.Pop() : OpenLine();
                OnTopWindow.Place(window, place);
            }
        }

        foreach (var window in spare)
        {
            OnTopWindow.Close(window);
        }
    }

    /// <summary>Null for a screen that isn't there now, or a place outside of it. The guide itself stays.</summary>
    private ScreenArea? PlaceOf(Guide guide)
    {
        if (guide.Screen > _screens.Count)
        {
            return null;
        }

        var area = _screens[guide.Screen - 1].Area;

        return guide.IsUpright
            ? guide.At < area.Width ? new(area.Left + guide.At, area.Top, 1, area.Height) : null
            : guide.At < area.Height ? new(area.Left, area.Top + guide.At, area.Width, 1) : null;
    }

    private static nint OpenLine()
    {
        var window = OnTopWindow.OpenClear("Kitbelt.Guide", "Kitbelt guide", OnTopWindow.MarkColor);
        OnTopWindow.ShowColor(window);
        return window;
    }
}
