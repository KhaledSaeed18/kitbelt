using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Hashes;

/// <summary>Shows the hashes of a text or a file, compares them with a hash, or makes HMACs with a key.</summary>
public static partial class HashTool
{
    private const string Show = "show";
    private const string All = "All";

    private const string Box = "box";
    private const string ByItself = "Decide by itself";
    private const string Compare = "A hash to compare with";
    private const string Key = "A key for HMAC";

    private const string Form = "form";
    private const string SmallHex = "Hex in small letters";
    private const string CapitalHex = "Hex in capital letters";
    private const string Base64 = "Base64";

    // The sizes of the hashes in bytes, from CRC-32 to SHA-512.
    private static readonly int[] Sizes = [4, 16, 20, 32, 48, 64];

    public static TextTool Tool { get; } = new()
    {
        Id = "hashes",
        Name = "Hashes",
        Description = "MD5, SHA and checksums of text and files",
        Group = ToolGroups.Text,
        Section = "Generate",
        Icon = "\uE928",
        OtherWords = ["md5", "sha256", "sha1", "sha512", "checksum", "hmac", "digest"],
        InputHint = "Type or paste text, or the path of a file",
        Field = new("Compare or key", "A hash to compare with, or the key for HMAC"),
        Options =
        [
            new(Show, "Show", [All, .. Digests.Names]),
            new(Box, "The box above holds", ByItself, Compare, Key),
            new(Form, "Write hashes in", SmallHex, CapitalHex, Base64),
        ],
        KeepLines = true,
        Fits = text => LooksLikePath().IsMatch(text),
        Run = Run,
    };

    /// <summary>It isn't looked for, because a path on a server that is off would take seconds.</summary>
    [GeneratedRegex(@"\A\s*""?([A-Za-z]:|\\\\[^\\/\s]+)\\[^\r\n""]+""?\s*\z")]
    private static partial Regex LooksLikePath();

    private static TextResult Run(TextInput input)
    {
        if (input.Text.Length == 0)
        {
            return TextResult.Empty;
        }

        var show = input.Options[Show];
        byte[]? expected = null;
        byte[]? key = null;

        if (input.Field.Trim().Length > 0)
        {
            expected = input.Options[Box] == Key ? null : ExpectedHash(input.Field);

            if (expected is null)
            {
                if (input.Options[Box] == Compare)
                {
                    return new TextResult("") { Problem = new("This isn't a hash. Paste one in hex or Base64.", 0, InField: true) };
                }

                key = Encoding.UTF8.GetBytes(input.Field);
            }
        }

        if (show != All && !Digests.IsSupported(show))
        {
            return AboutAll("SHA-3 needs Windows 11 24H2 or later.");
        }

        if (key is not null && show == Digests.Crc)
        {
            return AboutAll("CRC-32 doesn't take a key. Empty the box above, or show another hash.");
        }

        var file = FileIn(input.Text);
        List<Digest> digests;

        try
        {
            using var data = file is null ? (Stream)new MemoryStream(Encoding.UTF8.GetBytes(input.Text)) : OpenShared(file);

            // A hash to compare with is looked for among all of them, whichever is shown.
            digests = Digests.Of(data, expected is null && show != All ? [show] : Digests.Names, key);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return AboutAll($"Kitbelt can't read this file. {problem.Message}");
        }

        var match = expected is null ? null : digests.FirstOrDefault(digest => digest.Bytes.AsSpan().SequenceEqual(expected));
        var shown = show == All ? digests : digests.Where(digest => digest.Name.EndsWith(show, StringComparison.Ordinal)).ToList();
        var width = shown.Max(digest => digest.Name.Length) + 2;

        return new TextResult(shown.Count == 1
            ? Write(shown[0].Bytes, input.Options[Form])
            : string.Join('\n', shown.Select(digest => digest.Name.PadRight(width) + Write(digest.Bytes, input.Options[Form]))))
        {
            // Behind a long hash, a mark would be out of sight, so the note says which one matches.
            Note = expected is not null ? match is null ? "Matches none" : $"Matches {match.Name}"
                : key is not null ? "HMAC with the key"
                : file is not null ? $"Of the file, {Size(file.Length)}"
                : "Of the text, as UTF-8",
        };
    }

    /// <summary>
    /// A hash in hex or Base64. It may be pasted with the name of the file, as sha256sum writes it, or with
    /// the name of the hash in front, as in sha256-... in HTML.
    /// </summary>
    private static byte[]? ExpectedHash(string text)
    {
        var words = text.Split((char[])[' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

        foreach (var word in words)
        {
            var hash = NamedHash().Replace(word, "");
            byte[]? bytes = null;

            // Certificates and .NET write 2c:f2:4d or 2C-F2-4D.
            if (InPairs().IsMatch(word))
            {
                hash = word.Replace(":", "").Replace("-", "");
            }

            if (hash.Length % 2 == 0 && hash.All(char.IsAsciiHexDigit))
            {
                bytes = Convert.FromHexString(hash);
            }
            else
            {
                var buffer = new byte[hash.Length];

                if (Convert.TryFromBase64String(hash, buffer, out var written))
                {
                    bytes = buffer[..written];
                }
            }

            // A CRC-32 is so short that a word such as deadbeef in a longer key looks the same.
            if (bytes is not null && Sizes.Contains(bytes.Length) && (bytes.Length > 4 || words.Length <= 2))
            {
                return bytes;
            }
        }

        return null;
    }

    [GeneratedRegex("^[A-Za-z0-9]{2,12}[:-]")]
    private static partial Regex NamedHash();

    [GeneratedRegex("^[0-9A-Fa-f]{2}([:-][0-9A-Fa-f]{2}){3,}$")]
    private static partial Regex InPairs();

    /// <summary>Also opens a file that another program is writing to right now, such as a log.</summary>
    private static FileStream OpenShared(FileInfo file) =>
        file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    /// <summary>The file, when the input is the full path of one, as Explorer's "Copy as path" gives it.</summary>
    private static FileInfo? FileIn(string text)
    {
        var path = text.Trim().Trim('"');

        // A comment such as //example isn't a path, but Windows would look for a PC with that name. The same
        // goes for \\server without a file.
        if (path.Contains('\n')
            || path.StartsWith("//", StringComparison.Ordinal)
            || path.StartsWith(@"\\.\", StringComparison.Ordinal)
            || !Path.IsPathFullyQualified(path)
            || Path.GetPathRoot(path)!.Length >= path.Length - 1)
        {
            return null;
        }

        try
        {
            var file = new FileInfo(path);
            return file.Exists ? file : null;
        }
        catch (Exception problem) when (problem is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string Write(byte[] bytes, string form) => form switch
    {
        CapitalHex => Convert.ToHexString(bytes),
        Base64 => Convert.ToBase64String(bytes),
        _ => Convert.ToHexStringLower(bytes),
    };

    private static string Size(long bytes) => bytes switch
    {
        1 => "1 byte",
        < 1024 => $"{bytes} bytes",
        < 1024 * 1024 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0:0.#} KB"),
        < 1024L * 1024 * 1024 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0 / 1024:0.#} MB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0 / 1024 / 1024:0.#} GB"),
    };

    private static TextResult AboutAll(string message) => new("") { Problem = new(message, 0) { IsAboutAll = true } };
}
