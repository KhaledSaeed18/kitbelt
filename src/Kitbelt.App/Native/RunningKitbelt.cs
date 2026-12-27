using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Kitbelt.Native;

/// <summary>Knows whether a Kitbelt with the same settings folder already runs.</summary>
internal sealed class RunningKitbelt : IDisposable
{
    /// <summary>Sent to the Kitbelt that already runs, to show its window.</summary>
    public const uint ShowMessage = 0x8002;

    /// <summary>Sent by the installer, after asking, before it replaces or removes the files of Kitbelt.</summary>
    public const uint QuitMessage = 0x8003;

    private readonly Mutex _mutex;

    public RunningKitbelt(string settingsFolder)
    {
        var folder = Encoding.UTF8.GetBytes(settingsFolder.ToUpperInvariant());
        Name = $"Kitbelt-{Convert.ToHexString(SHA256.HashData(folder))[..16]}";
        _mutex = new Mutex(initiallyOwned: false, Name, out var isFirst);
        IsFirst = isFirst;
    }

    public string Name { get; }

    public bool IsFirst { get; }

    public void ShowFirst()
    {
        const int anyProcess = -1;

        // The first one may still be starting, so give it a moment.
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (MessageWindow.Find(Name) is var window and not 0)
            {
                AllowSetForegroundWindow(anyProcess);
                PostMessageW(window, ShowMessage, 0, 0);
                return;
            }

            Thread.Sleep(100);
        }
    }

    public void Dispose() => _mutex.Dispose();

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int process);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(nint window, uint message, nint wParam, nint lParam);
}
