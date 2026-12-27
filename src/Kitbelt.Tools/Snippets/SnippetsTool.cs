using Kitbelt.Core;
using Kitbelt.Tools.Agents;
using Kitbelt.Tools.Texts;

namespace Kitbelt.Tools.Snippets;

/// <summary>Keeps texts under a short name. Typed after a ; in any app, the name becomes the text.</summary>
public static class SnippetsTool
{
    private const string Expand = "expand";
    private const string IsWanted = "On";
    private const int ShortestName = 2;
    private const int LongestName = 30;

    public static ListTool Tool { get; } = new()
    {
        Id = "snippets",
        Name = "Snippets",
        Description = "Type ;mail in any app to get a long text",
        Group = ToolGroups.Everyday,
        Section = "At hand",
        Icon = "\uE8C8",
        OtherWords = ["text expander", "abbreviation", "shortcut text", "autotext", "new snippet", "canned response"],
        Options = [new(Expand, "Replace them while I type", "Off", IsWanted) { IsOnlyForApp = true }],
        SearchHint = "Search by name or first words",
        Read = options => List(Files(), IsOn(options), Switch),
        New = new EditAction("New snippet", () => Draft("New snippet", "", "", (name, text) => Files().Add(name, text))),
        NothingFound = typed => typed.Length == 0
            ? "No snippets yet. \"New snippet\" in Kitbelt saves one."
            : $"No snippet found for \"{typed}\".",
    };

    /// <summary>Turns replacing on or off. The app sets it, because only the app can do that.</summary>
    public static Action<bool>? Switch { get; set; }

    /// <summary>The option that <see cref="Switch"/> changes, and its value for on or off.</summary>
    public static (ToolOption Option, string Choice) ChoiceFor(bool isOn) => (Tool.Options[0], isOn ? IsWanted : Tool.Options[0].Choices[0]);

    public static bool IsOn(IReadOnlyDictionary<string, string> options) => options.GetValueOrDefault(Expand) == IsWanted;

    /// <summary>All snippets that can be typed, by name. Files can also be made by hand.</summary>
    public static IReadOnlyDictionary<string, string> Texts() => Texts(Files());

    internal static IReadOnlyDictionary<string, string> Texts(TextFiles files) =>
        files.Read()
            .SelectMany(group => group.Texts)
            .Where(snippet => snippet.Text is not null && NameProblem(snippet.Name) is null)
            // The same name can be in two folders. The first one counts.
            .DistinctBy(snippet => snippet.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToDictionary(snippet => snippet.Name, snippet => snippet.Text!.TrimEnd('\n'), StringComparer.CurrentCultureIgnoreCase);

    internal static IReadOnlyList<ListSection> List(TextFiles files, bool isOn, Action<bool>? change)
    {
        var groups = files.Read();
        var hint = isOn
            ? new ListRow("state", "Snippets are replaced while you type")
            {
                Detail = "Type ; and the name in any app. Passwords and apps that run as administrator are left alone.",
                Main = Do("Turn off", () => change?.Invoke(false), "Snippets are off. Kitbelt sees no keys anymore."),
            }
            : new ListRow("state", "Snippets are off")
            {
                Detail = "To notice ;mail, Kitbelt has to see the keys you press in every app. It keeps none, except for letters after a ;",
                Main = Do("Turn on", () => change?.Invoke(true), "Snippets are on. Type ; and a name in any app."),
            };

        return
        [
            // In a terminal there is nothing to turn on.
            .. change is null || groups.Count == 0 ? Array.Empty<ListSection>() : [new("state", "While you type", [hint])],
            .. groups.Select(group => new ListSection(
                // A folder can have any name, also the one of the first section.
                group.Name is null ? "own" : $"in {group.Name}",
                group.Name ?? "Your snippets",
                [.. group.Texts.Select(snippet => Row(snippet, files))])),
        ];
    }

    private static ListRow Row(SavedText snippet, TextFiles files) =>
        snippet.Text is not { } text
            ? new(snippet.Path, snippet.Name) { Detail = snippet.Problem, Main = TextRows.OpenFolder(snippet), More = [TextRows.Delete(snippet, files)] }
            : new(snippet.Path, SnippetMatcher.Sign + snippet.Name)
            {
                Detail = NameProblem(snippet.Name) ?? AgentFiles.Short(text),
                Main = TextRows.Copy(text),
                More =
                [
                    new EditAction("Edit", () => Draft($"Edit {SnippetMatcher.Sign}{snippet.Name}", snippet.Name, text, (name, changed) => files.Change(snippet, name, changed))),
                    TextRows.OpenFolder(snippet),
                    TextRows.Delete(snippet, files),
                ],
            };

    private static TextDraft Draft(string title, string name, string text, Func<string, string, string?> save) =>
        new(title, name, "Such as mail, for ;mail", text, (typed, changed) => Save(typed, changed, save))
        {
            TextHint = "{date}, {time}, {clipboard} and {cursor} are filled in",
        };

    internal static string? Save(string typed, string text, Func<string, string, string?> save)
    {
        var name = typed.Trim().TrimStart(SnippetMatcher.Sign);
        return NameProblem(name) ?? save(name, text);
    }

    private static string? NameProblem(string name) =>
        name.Length == 0 ? "Type a short name, such as mail."
        : name.Length is < ShortestName or > LongestName ? $"A name has {ShortestName} to {LongestName} letters."
        : name.All(letter => char.IsLetterOrDigit(letter) || letter is '-' or '_') ? null
        : "A name can only have letters, digits, - and _.";

    private static DoAction Do(string name, Action run, string done) =>
        new(name, () =>
        {
            run();
            return new(done, Worked: true);
        });

    private static TextFiles Files() => new(Path.Combine(SettingsFolder.Current, "snippets"), "snippet");
}
