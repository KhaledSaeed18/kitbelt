using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Kitbelt.Tools.KeepAwake;

/// <summary>
/// Asks Windows not to go to sleep, until it is disposed. Windows also drops it when Kitbelt ends in any
/// other way. Administrators see it, with its reason, in <c>powercfg /requests</c>.
/// </summary>
internal sealed class PowerRequest : IDisposable
{
    private const int Screen = 0;
    private const int System = 1;

    private nint _request;

    public PowerRequest(string reason, bool keepScreenOn)
    {
        const uint simpleText = 1;
        var context = new Reason { Flags = simpleText, Text = reason };

        _request = PowerCreateRequest(ref context);
        if (_request is 0 or -1)
        {
            throw new Win32Exception();
        }

        if (!PowerSetRequest(_request, System) || (keepScreenOn && !PowerSetRequest(_request, Screen)))
        {
            var problem = new Win32Exception();
            Dispose();
            throw problem;
        }
    }

    public void Dispose()
    {
        if (_request is not (0 or -1))
        {
            CloseHandle(_request);
            _request = 0;
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint PowerCreateRequest(ref Reason reason);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool PowerSetRequest(nint request, int kind);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);

    [StructLayout(LayoutKind.Sequential)]
    private struct Reason
    {
        public uint Version;
        public uint Flags;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string Text;

        // Room for the other, longer kind of reason.
        public nint Unused1;
        public nint Unused2;
    }
}
