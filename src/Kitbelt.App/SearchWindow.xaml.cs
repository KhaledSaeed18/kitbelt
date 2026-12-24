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
        App.Appearance.Add(Root);
    }

    /// <summary>
    /// The window that search was opened over. Only there while search opens what was chosen, and 0 otherwise.
    /// </summary>
    public nint OpenedOver { get; private set; }

    /// <summary>Shows search, or hides it when it is already there.</summary>
    public void Toggle()
    {
        if (AppWindow.IsVisible)
        {
            Hide();
            return;
        }

        OpenedOver = GetForegroundWindow();
        MatchCorners();
        MoveToPointer();
        Search.Start();
        Activate();
        SetForegroundWindow(_handle);
    }

    /// <summary>Windows cuts the corners of a window, so it has to know how they should look.</summary>
    private void MatchCorners()
    {
        const int cornerPreference = 33;
        const int square = 1;
        const int round = 2;

        var corners = App.Appearance.IsSquare ? square : round;
        DwmSetWindowAttribute(_handle, cornerPreference, ref corners, sizeof(int));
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

    private void Search_Closed() => Hide();

    private void Hide()
    {
        AppWindow.Hide();

        // The panel closes search first, and opens the tool right after it.
        DispatcherQueue.TryEnqueue(() => OpenedOver = AppWindow.IsVisible ? OpenedOver : 0);
    }

    private void Window_Activated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated)
        {
            Hide();
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out PointInt32 point);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);
}
