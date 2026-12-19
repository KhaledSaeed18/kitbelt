using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Native;

/// <summary>A shortcut that works in every app.</summary>
internal sealed class GlobalShortcut
{
    private const uint HotKeyMessage = 0x0312;
    private const uint NoRepeat = 0x4000;
    private const int Id = 1;

    private readonly nint _window;

    public GlobalShortcut(MessageWindow window)
    {
        _window = window.Handle;
        window.Received += (message, _, _) =>
        {
            if (message == HotKeyMessage)
            {
                Pressed?.Invoke();
            }
        };
    }

    public event Action? Pressed;

    /// <summary>Uses this shortcut from now on. Returns false when another app already has it.</summary>
    public bool Use(Shortcut? shortcut)
    {
        UnregisterHotKey(_window, Id);

        return shortcut is null
            || RegisterHotKey(_window, Id, (uint)shortcut.Modifiers | NoRepeat, (uint)shortcut.Key);
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint window, int id);
}
