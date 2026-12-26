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
    /// Waits until no other app uses it. Windows doesn't say when one does, and then the clipboard looks empty.
    /// </summary>
    /// <returns>False when another app doesn't let go of it.</returns>
    public static async Task<bool> Wait()
    {
        // Without a window of its own, Windows can take Kitbelt for the app that is using it, and end its turn.
        for (var waited = 0; !OpenClipboard(MainWindow.Handle); waited += TryEvery)
        {
            if (waited >= WaitFor)
            {
                return false;
            }

            await Task.Delay(TryEvery);
        }

        CloseClipboard();
        return true;
    }

    /// <summary>
    /// Returns false when another app doesn't let go of it. What is newer wins: once there is something else to
    /// copy, this one has nothing left to do.
    /// </summary>
    public static async Task<bool> TrySet(DataPackage copy, bool isRemembered = true)
    {
        var turn = ++_last;

        for (var waited = 0; turn == _last; waited += TryEvery)
        {
            try
            {
                if (isRemembered)
                {
                    Clipboard.SetContent(copy);
                }
                else
                {
                    Clipboard.SetContentWithOptions(copy, new() { IsAllowedInHistory = false, IsRoamable = false });
                }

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

    /// <summary>Another number each time that any app copies something.</summary>
    [DllImport("user32.dll", EntryPoint = "GetClipboardSequenceNumber")]
    public static extern uint Count();

    [DllImport("user32.dll")]
    private static extern bool OpenClipboard(nint window);

    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();
}
