using System.Runtime.InteropServices;
using Windows.ApplicationModel.DataTransfer;

namespace Kitbelt;

internal static class ClipboardText
{
    /// <summary>The copied text. Null when there is none, or when another app is using the clipboard right now.</summary>
    public static async Task<string?> Get()
    {
        try
        {
            var copied = Clipboard.GetContent();
            return copied.Contains(StandardDataFormats.Text) ? await copied.GetTextAsync() : null;
        }
        catch (COMException)
        {
            return null;
        }
    }

    /// <summary>Copies the text. Returns false when another app doesn't let go of the clipboard.</summary>
    /// <param name="isRemembered">Whether it goes into the clipboard history of Windows too.</param>
    public static Task<bool> TrySet(string text, bool isRemembered = true)
    {
        var copy = new DataPackage();
        copy.SetText(text);
        return ClipboardTurn.TrySet(copy, isRemembered);
    }
}
