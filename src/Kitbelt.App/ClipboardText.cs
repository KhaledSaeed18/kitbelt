using System.Runtime.InteropServices;
using Windows.ApplicationModel.DataTransfer;

namespace Kitbelt;

internal static class ClipboardText
{
    /// <summary>Copies the text. Returns false when another app is using the clipboard right now.</summary>
    public static bool TrySet(string text)
    {
        var copy = new DataPackage();
        copy.SetText(text);

        try
        {
            Clipboard.SetContent(copy);
            // Keeps it on the clipboard after Kitbelt is closed.
            Clipboard.Flush();
            return true;
        }
        catch (COMException)
        {
            return false;
        }
    }
}
