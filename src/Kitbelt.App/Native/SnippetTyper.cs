using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Kitbelt.Tools.Snippets;

namespace Kitbelt.Native;

/// <summary>
/// Replaces ;name by its text in the app where it is typed. It sees every key while it is on, and hands letters only to
/// the <see cref="SnippetMatcher"/>, which forgets them at once unless a snippet begins.
/// </summary>
internal sealed class SnippetTyper : IDisposable
{
    // Mark the keys that Kitbelt presses itself, and those of the user that it held back and passes on.
    private const nint Own = 0x4B424C54;
    private const nint PassedOn = 0x4B424C55;

    private const int KeyDown = 0x100;
    private const int KeyDownWithAlt = 0x104;

    private const int Backspace = 0x08;
    private const int Shift = 0x10;
    private const int Control = 0x11;
    private const int Alt = 0x12;
    private const int Left = 0x25;
    private const int V = 0x56;

    // Whoever stops in the middle of a snippet doesn't go on with it later.
    private const int ForgetAfter = 10_000;

    // Some apps ask for the clipboard late, and would paste what was there before.
    private const int PasteTakes = 500;

    // An app that doesn't answer must not hold up what the user types.
    private const int AnswerWithin = 300;

    private readonly IReadOnlyDictionary<string, string> _texts;
    private readonly SnippetMatcher _matcher;
    private readonly HookProcedure _procedure;
    private readonly Thread _thread;
    private readonly TaskCompletionSource<int> _started = new();
    private uint _threadId;
    private nint _window;
    private long _lastKey;

    // One snippet after the other, because each one needs the clipboard for a moment.
    private readonly SemaphoreSlim _turn = new(1);

    // While a name becomes a text, what is typed next has to wait, or it would end up in the middle.
    private readonly Lock _heldLock = new();
    private readonly List<PressedKey> _held = [];
    private Holder? _holder;

    /// <exception cref="Win32Exception">Windows doesn't allow it.</exception>
    public SnippetTyper(IReadOnlyDictionary<string, string> texts)
    {
        _texts = texts;
        _matcher = new(texts.Keys);

        // Kept in a field, because .NET can't see that Windows still uses it.
        _procedure = Receive;

        // Windows waits for every key, so the window of Kitbelt must not hold it up.
        _thread = new Thread(Listen) { IsBackground = true, Name = "Snippets", Priority = ThreadPriority.AboveNormal };
        _thread.Start();

        if (_started.Task.Result is var problem and not 0)
        {
            throw new Win32Exception(problem);
        }
    }

    private delegate nint HookProcedure(int code, nint message, nint key);

    public void Dispose()
    {
        const uint quit = 0x12;
        PostThreadMessageW(_threadId, quit, 0, 0);
        _thread.Join(1000);
    }

    private void Listen()
    {
        const int allKeys = 13;

        _threadId = GetCurrentThreadId();
        // Makes the queue that Dispose posts to.
        PeekMessageW(out _, 0, 0, 0, 0);
        var hook = SetWindowsHookExW(allKeys, _procedure, GetModuleHandleW(null), 0);
        _started.SetResult(hook == 0 ? Marshal.GetLastPInvokeError() : 0);

        while (hook != 0 && GetMessageW(out var message, 0, 0, 0) > 0)
        {
            DispatchMessageW(ref message);
        }

        UnhookWindowsHookEx(hook);
    }

    private nint Receive(int code, nint message, nint key)
    {
        if (code != 0)
        {
            return CallNextHookEx(0, code, message, key);
        }

        var pressed = Marshal.PtrToStructure<PressedKey>(key);

        if (pressed.Extra != Own)
        {
            if (pressed.Extra != PassedOn && Hold(pressed, isDown: message is KeyDown or KeyDownWithAlt))
            {
                return 1;
            }

            if (message == KeyDownWithAlt)
            {
                // For a menu.
                _matcher.Forget();
            }
            else if (message == KeyDown && Notice(pressed) is { } typed)
            {
                var window = GetForegroundWindow();
                var holder = new Holder();

                lock (_heldLock)
                {
                    _holder = holder;
                }

                // The app gets the last letter only after this returns.
                new Thread(() => Replace(typed, window, holder)) { IsBackground = true, Name = "Snippet" }.Start();
            }
        }

        return CallNextHookEx(0, code, message, key);
    }

    /// <summary>Keeps a key for later while a snippet is being replaced.</summary>
    private bool Hold(PressedKey pressed, bool isDown)
    {
        lock (_heldLock)
        {
            if (_holder is null)
            {
                return false;
            }

            var isHeld = _held.Exists(held => held.Key == pressed.Key);

            // The app knows that this one is down, so it has to hear at once that it goes up, and nothing of its repeats.
            if (!isHeld && (!isDown || IsDown((int)pressed.Key)))
            {
                return isDown;
            }

            _held.Add(pressed);
            return true;
        }
    }

    /// <summary>
    /// Passes on what was typed in the meantime, in the same order. If that completes another snippet, the rest waits
    /// for that one.
    /// </summary>
    private void LetGo(Holder holder)
    {
        while (true)
        {
            PressedKey next;

            lock (_heldLock)
            {
                if (_holder != holder)
                {
                    return;
                }

                if (_held.Count == 0)
                {
                    _holder = null;
                    return;
                }

                next = _held[0];
            }

            // Outside of the lock, because Windows asks Receive about it before this returns.
            Send([new()
            {
                Kind = 1,
                Key = (ushort)next.Key,
                Scan = (ushort)next.Scan,
                // Whether it is one of the keys on the right, and whether it goes up.
                Flags = (next.Flags & 1) | ((next.Flags & 0x80) != 0 ? 2u : 0),
                Extra = PassedOn,
            }]);

            lock (_heldLock)
            {
                // Only now, so that the same key can't go up before it went down.
                _held.RemoveAt(0);
            }
        }
    }

    private TypedSnippet? Notice(PressedKey pressed)
    {
        var window = GetForegroundWindow();
        var hasClicked = ((GetAsyncKeyState(1) | GetAsyncKeyState(2)) & 1) != 0;

        if (window != _window || hasClicked || Environment.TickCount64 - _lastKey > ForgetAfter)
        {
            _matcher.Forget();
        }

        _window = window;
        _lastKey = Environment.TickCount64;

        if (pressed.Key is Shift or 0x14 or (>= 0xA0 and <= 0xA5))
        {
            return null;
        }

        if (pressed.Key == Backspace)
        {
            _matcher.Back();
            return null;
        }

        var hasControl = IsDown(Control);
        var hasAlt = IsDown(Alt);

        // Ctrl and Alt together are AltGr, which many keyboards need for some signs.
        if (hasControl != hasAlt || IsDown(0x5B) || IsDown(0x5C) || LetterOf(pressed, window, hasControl) is not { } letter || char.IsControl(letter))
        {
            _matcher.Forget();
            return null;
        }

        return _matcher.Type(letter);
    }

    /// <summary>The letter in the keyboard layout of that window, or null for a key without one.</summary>
    private static char? LetterOf(PressedKey pressed, nint window, bool hasAltGr)
    {
        // Or else the next letter would lose its accent.
        const uint changeNothing = 4;

        var keys = new byte[256];
        keys[Shift] = (byte)(IsDown(Shift) ? 0x80 : 0);
        keys[Control] = keys[Alt] = (byte)(hasAltGr ? 0x80 : 0);

        var text = new char[4];
        var layout = GetKeyboardLayout(GetWindowThreadProcessId(window, out _));
        return ToUnicodeEx(pressed.Key, pressed.Scan, keys, text, text.Length, changeNothing, layout) == 1 ? text[0] : null;
    }

    private void Replace(TypedSnippet typed, nint window, Holder holder)
    {
        nint helper = 0;
        _turn.Wait();

        try
        {
            // Without an answer in time it could be one, so the name stays as it is.
            if (Task.Run(IsPassword) is var asked && (!asked.Wait(AnswerWithin) || asked.Result))
            {
                return;
            }

            // Something that is copied has to belong to a window.
            const nint onlyForMessages = -3;
            helper = CreateWindowExW(0, "STATIC", "", 0, 0, 0, 0, 0, onlyForMessages, 0, 0, 0);

            var clipboard = new ClipboardKeeper(helper);

            if (!clipboard.Remember() || !Until(() => !IsDown(Shift) && !IsDown(Control) && !IsDown(Alt)) || GetForegroundWindow() != window)
            {
                return;
            }

            var (text, back) = SnippetText.Fill(_texts[typed.Name], DateTime.Now, () => clipboard.Text);

            if (!clipboard.Set((text + typed.After).Replace("\n", "\r\n")))
            {
                clipboard.Restore();
                return;
            }

            Press([.. Enumerable.Repeat(Backspace, typed.Length)]);
            Wait(30);
            Send([Key(Control), Key(V), Key(V, isUp: true), Key(Control, isUp: true)]);

            if (back > 0)
            {
                Wait(120);
                Press([.. Enumerable.Repeat(Left, back + typed.After.Length)]);
            }

            LetGo(holder);
            Wait(PasteTakes);
            clipboard.Restore();
        }
        finally
        {
            LetGo(holder);
            DestroyWindow(helper);
            _turn.Release();
        }
    }

    /// <summary>Whether the box with the focus is for a password. Most apps say so.</summary>
    private static bool IsPassword()
    {
        const int isPassword = 30019;

        try
        {
            var automation = (IAutomation)Activator.CreateInstance(
                Type.GetTypeFromCLSID(new Guid("e22ad333-b25f-460c-83d0-0581107395c9"), throwOnError: true)!)!;
            return automation.GetFocusedElement().GetCurrentPropertyValue(isPassword) is true;
        }
        catch (Exception)
        {
            // The app says nothing, such as a terminal, or something odd. The kind of the problem depends on the app.
            return false;
        }
    }

    private static bool Until(Func<bool> isDone)
    {
        var watch = Stopwatch.StartNew();

        while (!isDone())
        {
            if (watch.ElapsedMilliseconds > 1000)
            {
                return false;
            }

            Wait(10);
        }

        return true;
    }

    /// <summary>Waits, and answers Windows meanwhile. Another app that copies something would wait for it.</summary>
    private static void Wait(int milliseconds)
    {
        const uint remove = 1;
        var watch = Stopwatch.StartNew();

        while (watch.ElapsedMilliseconds < milliseconds)
        {
            while (PeekMessageW(out var message, 0, 0, 0, remove))
            {
                DispatchMessageW(ref message);
            }

            Thread.Sleep(5);
        }
    }

    private static bool IsDown(int key) => GetAsyncKeyState(key) < 0;

    private static void Press(IReadOnlyList<int> keys) => Send([.. keys.SelectMany(key => new[] { Key(key), Key(key, isUp: true) })]);

    private static void Send(Input[] presses) => SendInput((uint)presses.Length, presses, Marshal.SizeOf<Input>());

    private static Input Key(int key, bool isUp = false)
    {
        const uint up = 2;
        const uint extended = 1;
        return new() { Kind = 1, Key = (ushort)key, Flags = (isUp ? up : 0) | (key == Left ? extended : 0), Extra = Own };
    }

    /// <summary>The one snippet that keys wait for.</summary>
    private sealed class Holder;

    /// <summary>A key for Windows. The space at the end is for a mouse, which is larger.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)]
        public uint Kind;

        [FieldOffset(8)]
        public ushort Key;

        [FieldOffset(10)]
        public ushort Scan;

        [FieldOffset(12)]
        public uint Flags;

        [FieldOffset(24)]
        public nint Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PressedKey
    {
        public uint Key;
        public uint Scan;
        public uint Flags;
        public uint Time;
        public nint Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Kind;
        public nint First;
        public nint Second;
        public uint Time;
        public int X;
        public int Y;
    }

    // Only the methods that are used have a name. The others keep the order that Windows expects.
    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAutomation
    {
        void Unused1();
        void Unused2();
        void Unused3();
        void Unused4();
        void Unused5();
        IElement GetFocusedElement();
    }

    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IElement
    {
        void Unused1();
        void Unused2();
        void Unused3();
        void Unused4();
        void Unused5();
        void Unused6();
        void Unused7();
        object? GetCurrentPropertyValue(int property);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookExW(int kind, HookProcedure procedure, nint module, uint thread);

    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(nint hook);

    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hook, int code, nint message, nint key);

    [DllImport("user32.dll")]
    private static extern int GetMessageW(out Message message, nint window, uint first, uint last);

    [DllImport("user32.dll")]
    private static extern bool PeekMessageW(out Message message, nint window, uint first, uint last, uint how);

    [DllImport("user32.dll")]
    private static extern nint DispatchMessageW(ref Message message);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessageW(uint thread, uint kind, nint first, nint second);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int process);

    [DllImport("user32.dll")]
    private static extern nint GetKeyboardLayout(uint thread);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ToUnicodeEx(uint key, uint scan, byte[] keys, [Out] char[] text, int length, uint how, nint layout);

    [DllImport("user32.dll")]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowExW(
        uint extended, string kind, string name, uint style, int left, int top, int width, int height, nint parent, nint menu, nint module, nint data);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint window);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandleW(string? name);
}
