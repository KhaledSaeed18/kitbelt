using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Tools.Base64;

namespace Kitbelt.Cli;

/// <summary>Reads texts from files and pipes.</summary>
internal static partial class InputText
{
    // As much as Compare texts reads. Some tools need fifty times as much memory as the text has bytes.
    private const int MaxBytes = 100 * 1024 * 1024;

    private static readonly Encoding Utf8 = new UTF8Encoding(false, throwOnInvalidBytes: true);

    /// <summary>The file with this name, or null when the argument is a text.</summary>
    /// <exception cref="InputMistake">It can only be a file, but there is none.</exception>
    public static FileInfo? FileNamed(string argument)
    {
        // Windows would ask the network for a PC called example.com, only because of //example.com.
        if (argument.StartsWith("//", StringComparison.Ordinal) || argument.Contains('\n'))
        {
            return null;
        }

        if (File.Exists(argument))
        {
            return new FileInfo(argument);
        }

        var isFolder = Directory.Exists(argument);

        if (!IsSurelyPath().IsMatch(argument) && !(isFolder && MayBeFile(argument)))
        {
            return null;
        }

        throw new InputMistake(isFolder
            ? $"{argument} is a folder, not a file. If it is meant as a text, use a pipe."
            : $"There is no file {argument}. If it is meant as a text, use a pipe.");
    }

    /// <summary>Whether a text looks like the name of a file, such as data.json, so it may have a typo.</summary>
    public static bool MayBeFile(string argument) => argument.Length < 260 && LooksLikeFile().IsMatch(argument);

    /// <summary>Also opens a file that another program is writing to right now, such as a log.</summary>
    /// <exception cref="InputMistake">Windows doesn't allow it.</exception>
    public static FileStream Open(FileInfo file)
    {
        try
        {
            return file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new InputMistake($"Kitbelt can't read {file.Name}. {problem.Message}");
        }
    }

    /// <summary>All of a text, with \n at the end of each line, as the app hands it to a tool.</summary>
    /// <param name="name">What to call it in a message.</param>
    /// <exception cref="InputMistake">It isn't text, or there is too much of it.</exception>
    public static string Read(Stream data, string name)
    {
        var bytes = ReadBytes(data, name);

        // TextBytes refuses most control characters, but old sources have page breaks.
        var text = TextBytes.Read(bytes)?.Text
            ?? (bytes.Contains((byte)0) ? null : ReadUtf8(bytes))
            ?? throw new InputMistake(TextBytes.KindOf(bytes) is { } kind
                ? $"{name} isn't text, but {kind}."
                : $"{name} isn't text in UTF-8 or UTF-16.");

        return WithSimpleLines(text);
    }

    public static string WithSimpleLines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

    private static byte[] ReadBytes(Stream data, string name)
    {
        var bytes = new MemoryStream();
        var buffer = new byte[1 << 16];

        try
        {
            while (data.Read(buffer) is > 0 and var read)
            {
                if (bytes.Length + read > MaxBytes)
                {
                    throw new InputMistake($"{name} is too large. Kitbelt takes texts of up to {MaxBytes >> 20} MB.");
                }

                bytes.Write(buffer, 0, read);
            }
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new InputMistake($"Kitbelt can't read {name}. {problem.Message}");
        }

        return bytes.ToArray();
    }

    private static string? ReadUtf8(byte[] bytes)
    {
        try
        {
            return Utf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    /// <summary>C:\..., \\server\..., .\..., ..\... and ~\..., with either slash.</summary>
    [GeneratedRegex(@"^([A-Za-z]:[\\/]|\\\\|\.{1,2}[\\/]|~[\\/])")]
    private static partial Regex IsSurelyPath();

    [GeneratedRegex(@"^(?!\w+://)[^\s:*?""<>|]+\.[A-Za-z][A-Za-z0-9]{0,7}$")]
    private static partial Regex LooksLikeFile();
}
