using System.Runtime.InteropServices;

namespace Kitbelt.Native;

/// <summary>The fonts of this PC.</summary>
internal static class InstalledFonts
{
    private const byte AnyCharset = 1;
    private const byte SymbolCharset = 2;

    private delegate int FontFound(in Font font, nint metrics, uint kind, nint parameter);

    /// <summary>Their names by the alphabet, without those that only have symbols.</summary>
    public static IReadOnlyList<string> Names()
    {
        var names = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
        var screen = GetDC(0);

        try
        {
            var any = new Font { Charset = AnyCharset, Name = "" };
            EnumFontFamiliesExW(
                screen,
                any,
                (in Font font, nint _, uint _, nint _) =>
                {
                    // With an @ it is the same font for text from top to bottom.
                    if (font.Charset != SymbolCharset && !font.Name.StartsWith('@'))
                    {
                        names.Add(font.Name);
                    }

                    return 1;
                },
                0,
                0);
        }
        finally
        {
            ReleaseDC(0, screen);
        }

        return [.. names];
    }

    [DllImport("user32.dll")]
    private static extern nint GetDC(nint window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(nint window, nint context);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern int EnumFontFamiliesExW(nint context, in Font font, FontFound found, nint parameter, uint flags);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Font
    {
        public int Height;
        public int Width;
        public int Escapement;
        public int Orientation;
        public int Weight;
        public byte Italic;
        public byte Underline;
        public byte StrikeOut;
        public byte Charset;
        public byte OutPrecision;
        public byte ClipPrecision;
        public byte Quality;
        public byte PitchAndFamily;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Name;
    }
}
