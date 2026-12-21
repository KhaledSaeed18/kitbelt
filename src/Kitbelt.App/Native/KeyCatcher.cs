using System.ComponentModel;
using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Native;

/// <summary>
/// Gets key combinations before Windows gives them to anyone, for as long as the user chooses a shortcut.
/// Otherwise one that another app already has would do its work there, and nothing would happen here.
/// </summary>
internal sealed class KeyCatcher : IDisposable
{
    private const int Tab = 0x09;
    private const int Escape = 0x1B;
    private const int Nothing = 0xFF;

    private readonly Func<ShortcutModifiers, int, bool> _catch;
    private readonly HookProcedure _procedure;
    private readonly nint _hook;

    /// <param name="catch">
    /// Gets the keys that are held and the key that is pressed with them. Returns whether it takes them.
    /// It has to be quick, because all of Windows waits for it.
    /// </param>
    public KeyCatcher(Func<ShortcutModifiers, int, bool> @catch)
    {
        const int allKeys = 13;

        _catch = @catch;

        // Kept in a field, because .NET can't see that Windows still uses it.
        _procedure = Receive;
        _hook = SetWindowsHookExW(allKeys, _procedure, GetModuleHandleW(null), 0);

        if (_hook == 0)
        {
            throw new Win32Exception();
        }
    }

    private delegate nint HookProcedure(int code, nint message, nint key);

    public void Dispose() => UnhookWindowsHookEx(_hook);

    private nint Receive(int code, nint message, nint key)
    {
        const int keyDown = 0x100;
        const int keyDownWithAlt = 0x104;

        if (code == 0 && message is keyDown or keyDownWithAlt)
        {
            var number = Marshal.ReadInt32(key);
            var held = Held();

            // Without another key it is only typing. Alt+Tab has to work, whatever happens here.
            if (!IsModifier(number) && number is not (Tab or Escape or Nothing)
                && held is not (ShortcutModifiers.None or ShortcutModifiers.Shift)
                && _catch(held, number))
            {
                // Windows would see Win or Alt pressed alone, and open the Start menu or a menu.
                const uint up = 2;
                keybd_event(Nothing, 0, 0, 0);
                keybd_event(Nothing, 0, up, 0);
                return 1;
            }
        }

        return CallNextHookEx(0, code, message, key);
    }

    private static bool IsModifier(int key) => key is (>= 0x10 and <= 0x12) or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5);

    private static ShortcutModifiers Held() =>
        Held(0x11, ShortcutModifiers.Ctrl)
        | Held(0x12, ShortcutModifiers.Alt)
        | Held(0x10, ShortcutModifiers.Shift)
        | Held(0x5B, ShortcutModifiers.Win)
        | Held(0x5C, ShortcutModifiers.Win);

    private static ShortcutModifiers Held(int key, ShortcutModifiers modifier) =>
        GetAsyncKeyState(key) < 0 ? modifier : ShortcutModifiers.None;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookExW(int kind, HookProcedure procedure, nint module, uint thread);

    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(nint hook);

    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hook, int code, nint message, nint key);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte key, byte scan, uint flags, nint extra);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandleW(string? name);
}
