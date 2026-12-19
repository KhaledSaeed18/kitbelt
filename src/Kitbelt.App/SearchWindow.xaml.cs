using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.Graphics;

namespace Kitbelt;

/// <summary>Search on top of whatever is on screen. It goes away as soon as something else is used.</summary>
public sealed partial class SearchWindow : Window
{
    private const double PanelWidth = 600;

    private readonly nint _handle;

    public SearchWindow()
    {
        InitializeComponent();

        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        AppWindow.SetPresenter(OverlappedPresenter.CreateForContextMenu());
        AppWindow.IsShownInSwitchers = false;

        const int cornerPreference = 33;
        var round = 2;
        DwmSetWindowAttribute(_handle, cornerPreference, ref round, sizeof(int));
    }

    /// <summary>Shows search, or hides it when it is already there.</summary>
    public void Toggle()
    {
        if (AppWindow.IsVisible)
        {
            AppWindow.Hide();
            return;
        }

        MoveToPointer();
        Search.Start();
        Activate();
        SetForegroundWindow(_handle);
    }

    /// <summary>The upper middle of the screen the user is working on.</summary>
    private void MoveToPointer()
    {
        GetCursorPos(out var pointer);
        var screen = DisplayArea.GetFromPoint(pointer, DisplayAreaFallback.Nearest).WorkArea;

        // Once to reach the screen, then again in the right size for it.
        AppWindow.Move(new PointInt32(screen.X, screen.Y));
        Fit();
        AppWindow.Move(new PointInt32(
            screen.X + ((screen.Width - AppWindow.Size.Width) / 2),
            screen.Y + (screen.Height / 5)));
    }

    /// <summary>Makes the window exactly as high as its results.</summary>
    private void Fit()
    {
        Search.Measure(new Size(PanelWidth, double.PositiveInfinity));

        var scale = GetDpiForWindow(_handle) / 96.0;
        AppWindow.ResizeClient(new SizeInt32(
            (int)Math.Ceiling(PanelWidth * scale),
            (int)Math.Ceiling(Search.DesiredSize.Height * scale)));
    }

    private void Search_ResultsChanged() => Fit();

    private void Search_Closed() => AppWindow.Hide();

    private void Window_Activated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated)
        {
            AppWindow.Hide();
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out PointInt32 point);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);
}
