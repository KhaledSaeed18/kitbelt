using System.ComponentModel;
using System.Runtime.InteropServices;
using Kitbelt.Core;
using Kitbelt.Native;

namespace Kitbelt;

/// <summary>Lets the user aim with a screen tool, copies what they click, and remembers it until Kitbelt quits.</summary>
public sealed class ScreenPicker(ToolOptions options)
{
    private readonly Dictionary<string, ScreenResult> _last = [];

    /// <summary>Raised when something was picked, or when aiming isn't possible.</summary>
    public event Action? Changed;

    /// <summary>Why the user can't aim right now.</summary>
    public string? Problem { get; private set; }

    /// <summary>Shows what was typed as if it had been picked. Nothing is copied, because nobody clicked.</summary>
    public void Show(ScreenTool tool, ScreenResult result)
    {
        _last[tool.Id] = result;
        Changed?.Invoke();
    }

    public ScreenResult? LastOf(ScreenTool tool) => _last.GetValueOrDefault(tool.Id);

    public void Start(ScreenTool tool)
    {
        var chosen = options.Of(tool);

        try
        {
            Problem = null;
            WithoutKitbelt(() => ScreenOverlay.Open(
                tool.Aim,
                spot => tool.Read(spot, chosen),
                result => Pick(tool, result),
                $"{tool.ClickNote}, Esc to cancel"));
        }
        catch (Win32Exception problem)
        {
            Problem = $"Windows doesn't show Kitbelt the screen right now. {problem.Message}";
        }

        Changed?.Invoke();
    }

    private string Pick(ScreenTool tool, ScreenResult result)
    {
        _last[tool.Id] = result;
        var copied = ClipboardText.TrySet(result.Text);
        Changed?.Invoke();

        return copied ? "Copied" : "Not copied, the clipboard is in use";
    }

    /// <summary>
    /// Keeps Kitbelt's own windows out of the picture, so what is behind them can be picked. They stay
    /// where they are, below the picture.
    /// </summary>
    private static void WithoutKitbelt(Action takePicture)
    {
        const uint visible = 0;
        const uint leftOut = 0x11;

        ShowInPictures(leftOut);

        try
        {
            // Windows needs to draw the screen once more without them.
            DwmFlush();
            DwmFlush();
            takePicture();
        }
        finally
        {
            ShowInPictures(visible);
        }
    }

    private static void ShowInPictures(uint how) =>
        EnumThreadWindows(
            GetCurrentThreadId(),
            (window, _) =>
            {
                if (IsWindowVisible(window))
                {
                    SetWindowDisplayAffinity(window, how);
                }

                return true;
            },
            0);

    private delegate bool WindowFound(nint window, nint value);

    [DllImport("user32.dll")]
    private static extern bool EnumThreadWindows(uint thread, WindowFound found, nint value);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern bool SetWindowDisplayAffinity(nint window, uint how);

    [DllImport("dwmapi.dll")]
    private static extern int DwmFlush();
}
