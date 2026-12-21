using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Kitbelt.Cli;

/// <summary>
/// The real terminal. What goes to a file or another program is UTF-8, and a window gets its letters
/// directly, so neither depends on the code page, which is an old one in most windows.
/// </summary>
internal sealed partial class WindowsTerminal : IDisposable
{
    private const int StandardInput = -10;
    private const int StandardError = -12;

    public WindowsTerminal()
    {
        // With UTF-16, .NET writes letters instead of bytes, and leaves the code page of the window alone.
        if (!Console.IsOutputRedirected || !Console.IsErrorRedirected)
        {
            Console.OutputEncoding = Encoding.Unicode;
        }

        Streams = new Terminal(
            Console.IsInputRedirected && !IsGitBash(StandardInput) ? Console.OpenStandardInput() : null,
            Console.IsOutputRedirected ? Utf8(Console.OpenStandardOutput()) : Console.Out,
            Console.IsErrorRedirected ? Utf8(Console.OpenStandardError()) : Console.Error)
        {
            ShowsNotes = !Console.IsErrorRedirected || IsGitBash(StandardError),
            Width = Console.IsOutputRedirected ? null : WidthOfWindow(),
        };
    }

    public Terminal Streams { get; }

    public void Flush()
    {
        Streams.Output.Flush();
        Streams.Notes.Flush();
    }

    public void Dispose() => Streams.Pipe?.Dispose();

    /// <summary>A task that Windows starts can have no window at all.</summary>
    private static int? WidthOfWindow()
    {
        try
        {
            return Console.WindowWidth;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static StreamWriter Utf8(Stream stream) => new(stream, new UTF8Encoding(false), 1 << 16);

    /// <summary>
    /// Whether it is the window of Git Bash. Windows sees only a pipe there, and waiting for its end would
    /// look as if the command hangs.
    /// </summary>
    private static bool IsGitBash(int which)
    {
        const int nameInfo = 2;
        const int size = 1024;

        // The length of the name in bytes, and then the name.
        var buffer = new byte[size];

        return GetFileInformationByHandleEx(GetStdHandle(which), nameInfo, buffer, size)
            && BitConverter.ToInt32(buffer) is > 0 and <= size - 4 and var length
            && GitBashName().IsMatch(Encoding.Unicode.GetString(buffer, 4, length));
    }

    [GeneratedRegex(@"^\\(msys|cygwin)-[0-9a-f]+-pty[0-9]+-(from|to)-master")]
    private static partial Regex GitBashName();

    [DllImport("kernel32.dll")]
    private static extern nint GetStdHandle(int which);

    [DllImport("kernel32.dll")]
    private static extern bool GetFileInformationByHandleEx(nint file, int kind, byte[] buffer, int size);
}
