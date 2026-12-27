using System.ComponentModel;
using System.Runtime.InteropServices;
using Kitbelt.Core;
using Kitbelt.Native;

namespace Kitbelt;

/// <summary>Lets the user aim with a screen tool, copies what they click, and remembers it until Kitbelt quits.</summary>
public sealed class ScreenPicker(ToolOptions options)
{
    private const string InUse = "Not copied, the clipboard is in use";

    private const string IsNewer = "Not copied, you copied something else";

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
                picked => Pick(tool, chosen, picked),
                $"{tool.ClickNote}, Esc to cancel",
                tool.Views));
        }
        catch (Win32Exception problem)
        {
            Problem = $"Windows doesn't show Kitbelt the screen right now. {problem.Message}";
        }

        Changed?.Invoke();
    }

    private async Task<Picked> Pick(
        ScreenTool tool, IReadOnlyDictionary<string, string> chosen, Chosen picked)
    {
        var result = picked.Result;
        var copies = ClipboardTurn.Count();

        if (tool.ReadText is { } read && picked.Area is { } marked)
        {
            var pixels = picked.Picture.Copy(marked);
            result = (tool.ReadPicture is { } look ? await Task.Run(() => look(pixels, marked.Width, marked.Height)) : null)
                ?? await ReadText(read, chosen, pixels, marked);
        }

        if (tool.TakesPicture && picked.Area is { } part)
        {
            var screenshot = new Screenshot(picked.Picture.Copy(part), part.Width, part.Height, picked.Scale);
            result = result with { Screenshot = screenshot };
        }

        _last[tool.Id] = result;
        var note = result.Screenshot is { } taken ? await PictureFile.TryCopy(taken) ? "Copied. Draw on it in Kitbelt" : InUse
            : result.Text.Length == 0 ? "Nothing copied"
            // Reading text takes a moment, and what the user copied meanwhile is what they want to paste.
            : ClipboardTurn.Count() != copies ? IsNewer
            : await ClipboardText.TrySet(result.Text.Replace("\n", "\r\n")) ? "Copied"
            : InUse;
        Changed?.Invoke();

        return new(result, note);
    }

    private static async Task<ScreenResult> ReadText(
        Func<IReadOnlyList<ScreenLine>, IReadOnlyDictionary<string, string>, ScreenResult> read,
        IReadOnlyDictionary<string, string> chosen, byte[] pixels, ScreenArea area)
    {
        try
        {
            return await ScreenTextReader.Read(pixels, area.Width, area.Height) is { } lines
                ? read(lines, chosen)
                : new("") { Problem = "Windows has no text recognition for your languages. You can add a language in the settings of Windows." };
        }
        catch (Exception problem)
        {
            // It is a part of Windows that can be missing or broken.
            return new("") { Problem = $"Windows can't read text right now. {problem.Message}" };
        }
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
