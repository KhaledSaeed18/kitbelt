using System.Runtime.InteropServices;
using Windows.ApplicationModel.DataTransfer;

namespace Kitbelt;

/// <summary>Puts something on the clipboard, which only one app can use at a time.</summary>
internal static class ClipboardTurn
{
    // Most apps, such as a clipboard history, need it only for a moment.
    private const int WaitFor = 1000;
    private const int TryEvery = 50;

    private static int _last;

    /// <summary>
    /// Returns false when another app doesn't let go of it. What is newer wins: once there is something else to
    /// copy, this one has nothing left to do.
    /// </summary>
    public static async Task<bool> TrySet(DataPackage copy)
    {
        var turn = ++_last;

        for (var waited = 0; turn == _last; waited += TryEvery)
        {
            try
            {
                Clipboard.SetContent(copy);
                // Keeps it on the clipboard after Kitbelt is closed.
                Clipboard.Flush();
                return true;
            }
            catch (COMException) when (waited < WaitFor)
            {
                await Task.Delay(TryEvery);
            }
            catch (COMException)
            {
                return false;
            }
        }

        return true;
    }
}
