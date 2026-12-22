using System.Runtime.InteropServices;

namespace Kitbelt.Native;

/// <summary>An entry of the menu. One without a name is a line.</summary>
/// <param name="IsOn">Whether it has a check mark.</param>
internal sealed record TrayEntry(string? Name = null, Action? Run = null, bool IsOn = false);

/// <summary>The icon next to the clock. A click opens Kitbelt, a right-click shows a short menu.</summary>
internal sealed class TrayIcon
{
    private const uint ClickMessage = 0x8001;
    private const int Selected = 0x0400;
    private const int SelectedByKey = 0x0401;
    private const int MenuRequested = 0x007B;
    private const int NotificationClicked = 0x0405;

    private readonly nint _window;
    private readonly uint _taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
    private IconData _data;
    private Action? _told;

    public TrayIcon(MessageWindow window, string iconFile)
    {
        const uint fromFile = 0x10;
        const int smallIconWidth = 49;
        var size = GetSystemMetrics(smallIconWidth);

        _window = window.Handle;
        _data = new IconData
        {
            Size = Marshal.SizeOf<IconData>(),
            Window = _window,
            Id = 1,
            Message = ClickMessage,
            Icon = LoadImageW(0, iconFile, 1, size, size, fromFile),
            Tip = "Kitbelt",
            Version = 4,
        };

        window.Received += Receive;
        Add();
    }

    public event Action? Clicked;

    /// <summary>The entries of the menu, read each time it opens.</summary>
    public Func<IReadOnlyList<TrayEntry>> Menu { get; init; } = () => [];

    /// <summary>What shows when the pointer rests on the icon.</summary>
    public void SetTip(string tip)
    {
        _data.Tip = tip;
        _data.Flags = Parts.Tip | Parts.ShowTip;
        Shell_NotifyIconW(Change.Modify, ref _data);
    }

    /// <summary>Shows a notification from the icon.</summary>
    /// <param name="clicked">What a click on it does.</param>
    public void Tell(string title, string text, Action? clicked = null)
    {
        _told = clicked;
        _data.InfoTitle = title;
        _data.Info = text;
        _data.Flags = Parts.Info;
        Shell_NotifyIconW(Change.Modify, ref _data);
    }

    public void Remove() => Shell_NotifyIconW(Change.Delete, ref _data);

    private void Add()
    {
        _data.Flags = Parts.Message | Parts.Icon | Parts.Tip | Parts.ShowTip;
        Shell_NotifyIconW(Change.Add, ref _data);
        Shell_NotifyIconW(Change.SetVersion, ref _data);
    }

    private void Receive(uint message, nint wParam, nint lParam)
    {
        if (message == _taskbarCreated)
        {
            // Explorer was restarted and has forgotten the icon.
            Add();
        }
        else if (message == ClickMessage)
        {
            switch ((int)lParam & 0xFFFF)
            {
                case Selected or SelectedByKey:
                    Clicked?.Invoke();
                    break;
                case NotificationClicked:
                    _told?.Invoke();
                    break;
                case MenuRequested:
                    ShowMenu((short)wParam, (short)(wParam >> 16));
                    break;
            }
        }
    }

    private void ShowMenu(int x, int y)
    {
        const uint line = 0x800;
        const uint isChecked = 8;
        const uint returnChoice = 0x100;

        var entries = Menu();
        var menu = CreatePopupMenu();

        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            AppendMenuW(menu, entry.Name is null ? line : entry.IsOn ? isChecked : 0, (nuint)(index + 1), entry.Name);
        }

        // Without the focus, the menu would stay open after a click somewhere else.
        SetForegroundWindow(_window);
        var choice = TrackPopupMenuEx(menu, returnChoice, x, y, _window, 0);
        DestroyMenu(menu);

        if (choice > 0)
        {
            entries[choice - 1].Run?.Invoke();
        }
    }

    private enum Change : uint
    {
        Add = 0,
        Modify = 1,
        Delete = 2,
        SetVersion = 4,
    }

    [Flags]
    private enum Parts : uint
    {
        Message = 1,
        Icon = 2,
        Tip = 4,
        Info = 0x10,
        ShowTip = 0x80,
    }

    [DllImport("shell32.dll")]
    private static extern bool Shell_NotifyIconW(Change change, ref IconData data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessageW(string name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint LoadImageW(nint instance, string name, uint type, int width, int height, uint options);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int metric);

    [DllImport("user32.dll")]
    private static extern nint CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(nint menu, uint options, nuint id, string? name);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(nint menu, uint options, int x, int y, nint window, nint area);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(nint menu);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct IconData
    {
        public int Size;
        public nint Window;
        public uint Id;
        public Parts Flags;
        public uint Message;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tip;
        public uint State;
        public uint StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string InfoTitle;
        public uint InfoFlags;
        public Guid Guid;
        public nint BalloonIcon;
    }
}
