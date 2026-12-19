using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Kitbelt.Native;

/// <summary>
/// A window that is never shown. Windows sends it what has to arrive even while Kitbelt has no
/// window on screen: the shortcut, clicks on the tray icon, and a second start of the app.
/// </summary>
internal sealed class MessageWindow
{
    private const string ClassName = "Kitbelt.Messages";

    /// <param name="name">How a second start of the app finds this window.</param>
    public MessageWindow(string name)
    {
        // Windows calls this for as long as the app runs, and .NET can't see that it is still in use.
        WindowProcedure procedure = Receive;
        GCHandle.Alloc(procedure);

        var window = new WindowClass
        {
            Procedure = Marshal.GetFunctionPointerForDelegate(procedure),
            ClassName = ClassName,
        };

        if (RegisterClassW(ref window) == 0)
        {
            throw new Win32Exception();
        }

        Handle = CreateWindowExW(0, ClassName, name, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        if (Handle == 0)
        {
            throw new Win32Exception();
        }
    }

    private delegate nint WindowProcedure(nint window, uint message, nint wParam, nint lParam);

    /// <summary>Raised for every message, with its number and its two values.</summary>
    public event Action<uint, nint, nint>? Received;

    public nint Handle { get; }

    /// <summary>The window of a Kitbelt that already runs, or zero.</summary>
    public static nint Find(string name) => FindWindowW(ClassName, name);

    private nint Receive(nint window, uint message, nint wParam, nint lParam)
    {
        Received?.Invoke(message, wParam, lParam);
        return DefWindowProcW(window, message, wParam, lParam);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern ushort RegisterClassW(ref WindowClass window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowExW(
        uint extendedStyle, string className, string name, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint value);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowW(string className, string name);

    [DllImport("user32.dll")]
    private static extern nint DefWindowProcW(nint window, uint message, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Style;
        public nint Procedure;
        public int ClassExtra;
        public int WindowExtra;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public string? MenuName;
        public string ClassName;
    }
}
