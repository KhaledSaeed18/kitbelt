using System.Globalization;
using System.Text;

namespace Kitbelt.Tools.Lines;

/// <summary>Writes a text or a name in another case.</summary>
internal static class LetterCase
{
    public static string Camel(string line)
    {
        var words = Words(line);
        return string.Concat(words.Take(1).Select(Lower).Concat(words.Skip(1).Select(Capital)));
    }

    public static string Pascal(string line) => string.Concat(Words(line).Select(Capital));

    public static string Snake(string line) => string.Join('_', Words(line).Select(Lower));

    public static string Constant(string line) => string.Join('_', Words(line).Select(word => word.ToUpperInvariant()));

    public static string Kebab(string line) => string.Join('-', Words(line).Select(Lower));

    /// <summary>Only letters that every web address can have.</summary>
    public static string Slug(string line)
    {
        // An accent becomes a letter of its own first, and is left out with the others.
        var plain = line.Replace("ß", "ss").Replace("æ", "ae").Replace("Æ", "AE").Replace("ø", "o").Replace("Ø", "O").Replace("ł", "l").Replace("Ł", "L")
            .Normalize(NormalizationForm.FormD)
            .Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark);

        return string.Join('-', Words(string.Concat(plain.Select(letter => char.IsAscii(letter) || letter == '\u2019' ? letter : ' '))).Select(Lower));
    }

    public static string Title(string line) => EachWord(line, (word, _) => Capital(word));

    /// <summary>A capital letter only at the start of each sentence.</summary>
    public static string Sentence(string line) => EachWord(line, (word, isFirst) => isFirst ? Capital(word) : Lower(word));

    /// <summary>
    /// The words of a sentence or of a name such as parseHTMLFile. A number belongs to the letters before it.
    /// </summary>
    internal static List<string> Words(string line)
    {
        var words = new List<string>();
        var word = new StringBuilder();

        for (var i = 0; i < line.Length; i++)
        {
            var letter = line[i];

            // Don't is one word.
            if (letter is '\'' or '\u2019' && word.Length > 0 && i + 1 < line.Length && char.IsLetter(line[i + 1]))
            {
                continue;
            }

            if (!IsPart(line, i))
            {
                End();
                continue;
            }

            // The start of Name in userName, and of File in HTMLFile.
            if (char.IsUpper(letter) && word.Length > 0
                && (!char.IsUpper(word[^1]) || (i + 1 < line.Length && char.IsLower(line[i + 1]))))
            {
                End();
            }

            word.Append(letter);
        }

        End();
        return words;

        void End()
        {
            if (word.Length > 0)
            {
                words.Add(word.ToString());
                word.Clear();
            }
        }
    }

    /// <summary>Letters and digits, with the accents and halves of a letter that belong to them.</summary>
    private static bool IsPart(string line, int at) =>
        char.IsLetterOrDigit(line, at) || (char.IsLowSurrogate(line[at]) && at > 0 && char.IsLetterOrDigit(line, at - 1))
        || CharUnicodeInfo.GetUnicodeCategory(line[at]) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;

    /// <summary>Changes the words, and leaves everything between them as it is.</summary>
    private static string EachWord(string line, Func<string, bool, string> change)
    {
        var result = new StringBuilder(line.Length);
        var isFirst = true;

        for (var i = 0; i < line.Length;)
        {
            var end = i;

            while (end < line.Length && (IsPart(line, end) || (end > i && line[end] is '\'' or '\u2019' && end + 1 < line.Length && char.IsLetter(line[end + 1]))))
            {
                end++;
            }

            if (end > i)
            {
                result.Append(change(line[i..end], isFirst));
                isFirst = false;
                i = end;
                continue;
            }

            // A dot inside a word, as in 1.5 or kitbelt.exe, ends no sentence.
            isFirst |= line[i] is '.' or '!' or '?' && (i + 1 == line.Length || char.IsWhiteSpace(line[i + 1]));
            result.Append(line[i++]);
        }

        return result.ToString();
    }

    private static string Lower(string word) => word.ToLowerInvariant();

    private static string Capital(string word) =>
        char.IsHighSurrogate(word[0]) ? word : char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant();
}
