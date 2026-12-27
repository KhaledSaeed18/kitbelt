using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Rename;

/// <summary>Works out the new names, and what is wrong with them. It changes nothing.</summary>
internal static class NamePlanner
{
    private const int LongestName = 255;

    // One pattern can take forever on a name that was made for it.
    private static readonly TimeSpan LongestSearch = TimeSpan.FromMilliseconds(250);

    private static readonly HashSet<string> Reserved = new(
        [
            "CON", "PRN", "AUX", "NUL",
            .. Enumerable.Range(1, 9).SelectMany(number => new[] { $"COM{number}", $"LPT{number}" }),
        ],
        StringComparer.OrdinalIgnoreCase);

    /// <param name="isPattern">Whether what to find is a regular expression.</param>
    /// <param name="withEnding">Whether .txt and the like may change too.</param>
    public static RenamePlan Plan(
        IReadOnlyList<string> files, string find, string replace, bool isPattern, LetterCase letters, bool withEnding)
    {
        Regex? search = null;

        if (find.Length > 0)
        {
            try
            {
                search = isPattern
                    ? new Regex(find, RegexOptions.CultureInvariant, LongestSearch)
                    : new Regex(Regex.Escape(find), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, LongestSearch);
            }
            catch (RegexParseException mistake)
            {
                return Unchanged(files, $"The pattern has a mistake at character {mistake.Offset + 1}.");
            }
        }

        var pattern = new NamePattern(replace);
        var names = new List<NewName>(files.Count);
        var number = 0;

        try
        {
            foreach (var file in files)
            {
                var (name, ending) = Split(Path.GetFileName(file), withEnding);

                if (search?.IsMatch(name) == false)
                {
                    names.Add(new(file, name + ending));
                    continue;
                }

                // With both boxes empty, only the case of the letters changes.
                var changed = search is null && replace.Length == 0
                    ? name
                    : NameOf(file, name, search, pattern, isPattern, number++);
                names.Add(new(file, InCase(changed, letters) + ending));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            return Unchanged(files, "The pattern takes too long for these names.");
        }

        return new(WithProblems(names));
    }

    private static string NameOf(
        string file, string name, Regex? search, NamePattern pattern, bool isPattern, int number)
    {
        var date = File.GetLastWriteTime(file);

        if (search is null)
        {
            return pattern.Fill(null, number, name, date);
        }

        var end = 0;

        return search.Replace(name, found =>
        {
            // After all of a name, .* also finds the nothing at its end, and nobody means that.
            var isRest = found.Length == 0 && found.Index == end && end > 0;
            end = found.Index + found.Length;

            return isRest ? "" : pattern.Fill(isPattern ? found : null, number, name, date);
        });
    }

    private static RenamePlan Unchanged(IReadOnlyList<string> files, string problem) =>
        new([.. files.Select(file => new NewName(file, Path.GetFileName(file)))]) { Problem = problem };

    /// <summary>A name that starts with its only dot, such as .gitignore, has no ending.</summary>
    private static (string Name, string Ending) Split(string name, bool withEnding)
    {
        var ending = withEnding ? "" : Path.GetExtension(name);
        return ending.Length == name.Length ? (name, "") : (name[..^ending.Length], ending);
    }

    private static string InCase(string name, LetterCase letters) => letters switch
    {
        LetterCase.Lower => name.ToLowerInvariant(),
        LetterCase.Upper => name.ToUpperInvariant(),
        _ => name,
    };

    private static NewName[] WithProblems(List<NewName> names)
    {
        var ours = names.Select(name => name.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var wanted = names.CountBy(name => name.NewPath, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(StringComparer.OrdinalIgnoreCase);

        return
        [
            .. names.Select(name => !name.IsChanged ? name : name with
            {
                Problem = MistakeIn(name.Name)
                    ?? (wanted[name.NewPath] > 1 ? "Two files would have this name."
                    : !ours.Contains(name.NewPath) && Path.Exists(name.NewPath) ? "There is already something with this name."
                    : null),
            }),
        ];
    }

    private static string? MistakeIn(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.StartsWith('.') && name.Trim('.', ' ').Length == 0)
        {
            return "Nothing is left of the name.";
        }

        // One of \ or / would even move the file somewhere else.
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) is >= 0 and var place)
        {
            return char.IsControl(name[place])
                ? "A name can't hold a control character."
                : $"A name can't hold {name[place]}";
        }

        return name[^1] is '.' or ' ' ? "Windows doesn't allow a dot or a space at the end."
            : Reserved.Contains(name.Split('.')[0].TrimEnd()) ? "Windows keeps this name for itself."
            : name.Length > LongestName ? "The name is too long."
            : null;
    }
}

internal enum LetterCase
{
    AsItIs,
    Lower,
    Upper,
}
