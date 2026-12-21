using System.Globalization;
using System.Text;

namespace Kitbelt.Core;

/// <summary>
/// Text in the form search compares: lower case, without accents, split into words.
/// </summary>
/// <param name="Joined">All words without spaces, so "qrcode" and "QR code" are the same.</param>
internal sealed record SearchText(string Joined, IReadOnlyList<string> Words)
{
    public static SearchText From(string text)
    {
        var words = new List<string>();
        var word = new StringBuilder();

        // Half an emoji can't be normalized, so it becomes a sign that stands for nothing.
        var valid = Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(text));

        foreach (var letter in valid.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(letter))
            {
                word.Append(char.ToLowerInvariant(letter));
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark && word.Length > 0)
            {
                words.Add(word.ToString());
                word.Clear();
            }
        }

        if (word.Length > 0)
        {
            words.Add(word.ToString());
        }

        return new SearchText(string.Concat(words), words);
    }
}
