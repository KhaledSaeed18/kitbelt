using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Native;

/// <summary>Shortcuts that work in every app.</summary>
internal sealed class GlobalShortcuts
{
    private const uint HotKeyMessage = 0x0312;
    private const uint NoRepeat = 0x4000;

    // Windows gets the place in the list plus one as the number, so zero is free for a try.
    private const int Try = 0;

    private readonly nint _window;
    private IReadOnlyList<Shortcut> _wanted = [];
    private Shortcut[] _refused = [];

    public GlobalShortcuts(MessageWindow window)
    {
        _window = window.Handle;
        window.Received += (message, id, _) =>
        {
            if (message == HotKeyMessage && id > Try && id <= _wanted.Count)
            {
                Pressed?.Invoke(_wanted[(int)id - 1]);
            }
        };
    }

    public event Action<Shortcut>? Pressed;

    /// <summary>Uses these from now on, and no others. Returns those that another app already has.</summary>
    public IReadOnlyList<Shortcut> Use(IReadOnlyList<Shortcut> shortcuts)
    {
        // One that was refused may be free by now.
        if (shortcuts.SequenceEqual(_wanted) && _refused.Length == 0)
        {
            return [];
        }

        for (var i = 0; i < _wanted.Count; i++)
        {
            UnregisterHotKey(_window, i + 1);
        }

        _wanted = shortcuts;
        _refused = [.. shortcuts.Where((shortcut, i) => !Register(shortcut, i + 1))];

        return _refused;
    }

    /// <summary>Whether Kitbelt has it already, or can get it.</summary>
    public bool CanUse(Shortcut shortcut)
    {
        if (_wanted.Contains(shortcut) && !_refused.Contains(shortcut))
        {
            return true;
        }

        var isFree = Register(shortcut, Try);

        if (isFree)
        {
            UnregisterHotKey(_window, Try);
        }

        return isFree;
    }

    private bool Register(Shortcut shortcut, int id) =>
        RegisterHotKey(_window, id, (uint)shortcut.Modifiers | NoRepeat, (uint)shortcut.Key);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint window, int id);
}
