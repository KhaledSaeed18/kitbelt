using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Patterns;

/// <summary>What is wrong with a pattern, in plain words, and where.</summary>
internal static class PatternMistake
{
    /// <summary>The place is a character of the pattern.</summary>
    public static (string Message, int Position) Explain(string pattern, RegexParseException mistake)
    {
        // .NET stops behind the mistake.
        var before = Math.Clamp(mistake.Offset - 1, 0, Math.Max(0, pattern.Length - 1));
        var sign = pattern.Length > 0 ? pattern[before] : ' ';

        return mistake.Error switch
        {
            RegexParseError.InsufficientClosingParentheses =>
                ("This ( is never closed. To find the bracket itself, write \\(.", PatternScan.Unclosed(pattern) ?? before),
            RegexParseError.InsufficientOpeningParentheses =>
                ("There is no ( for this ). To find the bracket itself, write \\).", before),
            RegexParseError.UnterminatedBracket =>
                ("This [ is never closed. To find the bracket itself, write \\[.", LastClass(pattern) ?? before),
            RegexParseError.QuantifierAfterNothing =>
                ($"There is nothing in front of {sign} to repeat. To find the sign itself, write \\{sign}.", before),
            RegexParseError.NestedQuantifiersNotParenthesized =>
                ($"What is in front of {sign} is repeated already. To repeat it again, put it in (?:...). To find the sign itself, write \\{sign}.", before),
            RegexParseError.ReversedQuantifierRange =>
                ("The smaller number comes first, as in {2,5}.", before),
            RegexParseError.QuantifierOrCaptureGroupOutOfRange =>
                ("This number is too large.", before),
            RegexParseError.UnescapedEndingBackslash =>
                ("A \\ needs something behind it. To find the backslash itself, write \\\\.", before),
            RegexParseError.UnrecognizedEscape when sign != 'k' =>
                ($"\\{sign} has no meaning in .NET.", Math.Max(0, before - 1)),
            RegexParseError.InsufficientOrInvalidHexDigits =>
                ("\\x needs two of 0-9 and A-F behind it, and \\u needs four.", before),
            RegexParseError.MissingControlCharacter or RegexParseError.UnrecognizedControlCharacter =>
                ("\\c needs a letter behind it, as in \\cM.", before),
            RegexParseError.InvalidUnicodePropertyEscape or RegexParseError.MalformedUnicodePropertyEscape =>
                ("\\p needs a name in braces behind it, as in \\p{L} for all letters.", before),
            RegexParseError.UnrecognizedUnicodeProperty =>
                (".NET doesn't know this kind of letter. It knows short names, such as \\p{Lu}, and blocks, such as \\p{IsGreek}.", before),
            RegexParseError.ReversedCharacterRange =>
                ("The range is the wrong way round. Write it as in a-z.", before),
            RegexParseError.ShorthandClassInCharacterRange =>
                ("A range goes from one letter to another. To find the - itself, write \\-.", before),
            RegexParseError.ExclusionGroupNotLast =>
                ("What is taken away has to come last, as in [a-z-[aeiou]].", before),
            RegexParseError.UndefinedNumberedReference or RegexParseError.UndefinedNamedReference
                or RegexParseError.AlternationHasUndefinedReference =>
                ("There is no group with this number or name.", before),
            RegexParseError.MalformedNamedReference or RegexParseError.UnrecognizedEscape =>
                ("\\k needs the name of a group behind it, as in \\k<name>.", before),
            RegexParseError.CaptureGroupNameInvalid =>
                ("The name of a group takes letters, digits and _, and can't start with a digit.", before),
            RegexParseError.CaptureGroupOfZero =>
                ("A group can't have the number 0. That is the whole match.", before),
            RegexParseError.UnterminatedComment =>
                ("This comment is never closed. It needs a ) at the end.", before),
            RegexParseError.InvalidGroupingConstruct =>
                ("After (? comes what kind of group it is, as in (?:...), (?=...) or (?<name>...).", before),
            _ => ("The condition after (? can't be read. It looks like (?(1)yes|no).", before),
        };
    }

    private static int? LastClass(string pattern) =>
        PatternScan.Parts(pattern, 0, pattern.Length) is [.., { Kind: PartKind.Class } last] ? last.Start : null;
}
