using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Tools.Rename;

/// <summary>Gives many files other names at once.</summary>
public static class BulkRenameTool
{
    private const string How = "find";
    private const string Letters = "letters";
    private const string Ending = "ending";
    private const string AsPattern = "As a pattern (regex)";
    private const string Lower = "all lowercase";
    private const string Upper = "ALL UPPERCASE";
    private const string WithEnding = "Changes too";

    public static RenameTool Tool { get; } = new()
    {
        Id = "bulk-rename",
        Name = "Bulk rename",
        Description = "Rename many files, with a preview",
        Group = ToolGroups.Everyday,
        Section = "Windows and files",
        Icon = "\uE8AC",
        OtherWords = ["rename files", "batch rename", "file names", "mass rename"],
        Options =
        [
            new(How, "Find", "As it is written", AsPattern),
            new(Letters, "Letters", "Stay as they are", Lower, Upper),
            new(Ending, "The ending, such as .jpg", "Stays as it is", WithEnding),
        ],
        Hint = "Choose files, or drop or paste them here. A folder stands for the files in it.",
        Find = new("find", "Find", "Empty for the whole name"),
        Replace = new("replace", "Replace with", "Such as Trip {n:001}"),
        About = "{n} counts 1, 2, 3, and {n:001} counts 001, 002, 003. {date} is the day the file was changed, "
            + "and {name} its name now.",
        FilesIn = FilesIn,
        Plan = input => NamePlanner.Plan(
            input.Files,
            input.Find,
            input.Replace,
            isPattern: input.Options[How] == AsPattern,
            input.Options[Letters] switch { Lower => LetterCase.Lower, Upper => LetterCase.Upper, _ => LetterCase.AsItIs },
            withEnding: input.Options[Ending] == WithEnding),
        Run = Renamer.Run,
    };

    /// <summary>In the order of Explorer, where 2 comes before 10. What Windows hides is left alone.</summary>
    internal static IReadOnlyList<string> FilesIn(IReadOnlyList<string> paths)
    {
        var visible = new EnumerationOptions { AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };

        return
        [
            .. paths
                .SelectMany(path => Directory.Exists(path) ? Directory.EnumerateFiles(path, "*", visible) : File.Exists(path) ? [path] : [])
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(Comparer<string>.Create(CompareNames)),
        ];
    }

    private static int CompareNames(string first, string second)
    {
        var folders = StrCmpLogicalW(Path.GetDirectoryName(first)!, Path.GetDirectoryName(second)!);
        return folders != 0 ? folders : StrCmpLogicalW(Path.GetFileName(first), Path.GetFileName(second));
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int StrCmpLogicalW(string first, string second);
}
