using System.ComponentModel;
using System.Runtime.InteropServices;
using Kitbelt.Core;
using Kitbelt.Tools.OnTop;

namespace Kitbelt.Tools.Design;

/// <summary>Shows an image above all apps, see-through, and lets clicks go to the app below.</summary>
internal sealed class DesignOverlay : OnTopThread
{
    private readonly BackgroundPicture _picture;
    private readonly BackgroundText _text;
    private readonly byte _opacity;
    private readonly double? _factor;

    private IReadOnlyList<DesktopScreen> _screens = [];
    private nint _image;
    private DesignHandle? _handle;
    private (Picture? Picture, double Factor) _shown;

    /// <param name="opacity">From 0 to 1.</param>
    /// <param name="factor">How much larger to show it, or null for the display scaling.</param>
    public DesignOverlay(BackgroundPicture picture, BackgroundText text, double opacity, double? factor)
    {
        _picture = picture;
        _text = text;
        _opacity = (byte)Math.Round(opacity * 255);
        _factor = factor;
        Place = DesignPlace.Read(text.Value);
        Start("Design");
        _picture.Changed += Tell;
        _text.Changed += Tell;
    }

    /// <summary>While it is dragged, it is already where the pointer is.</summary>
    public DesignPlace Place { get; private set; }

    public bool IsHidden { get; private set; }

    public DesktopScreen Screen => Place.ScreenOf(_screens);

    protected override IEnumerable<nint> Windows => _handle is null ? [_image] : [_image, _handle.Handle];

    protected override bool IsDragging => _handle?.IsDragging == true;

    public override void Dispose()
    {
        _picture.Changed -= Tell;
        _text.Changed -= Tell;
        base.Dispose();
    }

    /// <summary>Doesn't keep the place yet.</summary>
    public void MoveTo(DesignPlace place)
    {
        Place = place;

        const uint sameSizeAndOrder = 0x1 | 0x4 | 0x10;
        SetWindowPos(_image, 0, place.X, place.Y, 0, 0, sameSizeAndOrder);
        _handle!.Place(Screen);
    }

    public void Keep()
    {
        // It may be on a screen with another scaling now.
        ShowImage();
        _text.Use(Place.ToString());
    }

    /// <summary>Hides the design, or shows it again.</summary>
    public void Switch()
    {
        IsHidden = !IsHidden;
        ShowImage();
        _handle!.Place(Screen);
    }

    protected override void Update()
    {
        // Another image is there to be seen.
        IsHidden &= _picture.Value == _shown.Picture;
        MoveTo(DesignPlace.Read(_text.Value));
        ShowImage();
    }

    protected override void Open(IReadOnlyList<DesktopScreen> screens)
    {
        if (screens.Count == 0)
        {
            throw new Win32Exception("There is no screen.");
        }

        _screens = screens;
        _image = OnTopWindow.OpenClear("Kitbelt.Design", "Kitbelt design");
        _handle = new(this);
        ShowImage();
        _handle.Place(Screen);
    }

    protected override void Close()
    {
        base.Close();
        _image = 0;
        _handle = null;
        _shown = default;
    }

    private void ShowImage()
    {
        var wanted = (_picture.Value, _factor ?? Screen.Scale);

        if (wanted != _shown && wanted.Value is { } picture)
        {
            try
            {
                Draw(picture.Resize(wanted.Item2));
                _shown = wanted;
            }
            catch (Win32Exception) when (_shown.Picture is not null)
            {
                // There isn't enough memory for the new one, so the old one stays.
            }
        }

        const int hide = 0;
        const int showWithoutFocus = 4;
        ShowWindow(_image, IsHidden ? hide : showWithoutFocus);
    }

    /// <summary>Gives the image to Windows, which keeps a copy of its own.</summary>
    private void Draw(Picture picture)
    {
        // A negative height puts the first line first.
        var format = new BitmapFormat
        {
            Size = Marshal.SizeOf<BitmapFormat>(),
            Width = picture.Width,
            Height = -picture.Height,
            Planes = 1,
            BitsPerPixel = 32,
        };
        var context = CreateCompatibleDC(0);
        var bitmap = CreateDIBSection(context, ref format, 0, out var pixels, 0, 0);

        if (bitmap == 0)
        {
            DeleteDC(context);
            throw new Win32Exception("There isn't enough memory for the image.");
        }

        Marshal.Copy(picture.Pixels, 0, pixels, picture.Pixels.Length);
        var before = SelectObject(context, bitmap);

        var place = new Pair(Place.X, Place.Y);
        var size = new Pair(picture.Width, picture.Height);
        var start = default(Pair);
        var blend = new Blend { Opacity = _opacity, UsesPixels = 1 };
        const uint blended = 2;
        var isShown = UpdateLayeredWindow(_image, 0, ref place, ref size, context, ref start, 0, ref blend, blended);
        var error = Marshal.GetLastPInvokeError();

        SelectObject(context, before);
        DeleteObject(bitmap);
        DeleteDC(context);

        if (!isShown)
        {
            throw new Win32Exception(error);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(
        nint window, nint screen, ref Pair place, ref Pair size, nint from, ref Pair start, uint key, ref Blend blend, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int how);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint context);

    [DllImport("gdi32.dll")]
    private static extern nint CreateDIBSection(
        nint context, ref BitmapFormat format, uint usage, out nint pixels, nint section, uint offset);

    [DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint context, nint item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint context);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Pair(int X, int Y);

    [StructLayout(LayoutKind.Sequential)]
    private struct Blend
    {
        public byte Operation;
        public byte Flags;
        public byte Opacity;
        public byte UsesPixels;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapFormat
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitsPerPixel;
        public int Compression;
        public int ImageSize;
        public int HorizontalResolution;
        public int VerticalResolution;
        public int ColorsUsed;
        public int ColorsImportant;
    }
}
