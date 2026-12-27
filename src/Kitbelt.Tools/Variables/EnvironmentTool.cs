using System.Globalization;
using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.Admin;

namespace Kitbelt.Tools.Variables;

/// <summary>Shows and changes environment variables, with each folder of the PATH on its own.</summary>
public static partial class EnvironmentTool
{
    private const string PathName = "Path";

    // Windows takes no more for one variable.
    private const int MostLetters = 32_000;

    public static ListTool Tool { get; } = new()
    {
        Id = "environment",
        Name = "Environment variables",
        Description = "Edit variables and find broken PATH entries",
        Group = ToolGroups.System,
        Icon = "\uE9E9",
        OtherWords = ["path", "env", "env vars", "system variables"],
        SearchHint = "Search by name, value or folder",
        New = new("New variable", () => Draft("New variable", VariableStore.OfUser, null)),
        Read = _ => List(VariableStore.OfUser, VariableStore.OfPc, Directory.Exists),
        NothingFound = typed => $"Nothing found for \"{typed}\".",
    };

    internal static IReadOnlyList<ListSection> List(VariableStore user, VariableStore pc, Func<string, bool> isThere)
    {
        var (own, all) = (user.Read(), pc.Read());

        // The same folder in both lists is only looked at once, and that of the PC comes first.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ofPc = Folders("pc-path", "PATH of this PC", pc, all, isThere, seen);
        var ofUser = Folders("user-path", "Your PATH", user, own, isThere, seen);

        ListSection[] sections =
        [
            ofUser,
            Others("user", "Your variables", user, own) with { Note = "Programs see a change after their next start" },
            ofPc,
            Others("pc", "Variables of this PC", pc, all) with { Note = "A change needs an administrator" },
        ];

        return [.. sections.Where(section => section.Rows.Count > 0)];
    }

    private static ListSection Folders(
        string id, string name, VariableStore store, IReadOnlyList<Variable> variables, Func<string, bool> isThere, HashSet<string> seen)
    {
        var path = variables.FirstOrDefault(IsPath);
        var parts = Parts(path?.Value);
        var rows = new List<ListRow>();
        var missing = 0;

        for (var i = 0; i < parts.Length; i++)
        {
            var at = i;
            var folder = Environment.ExpandEnvironmentVariables(parts[i].Trim('"'));
            var isMissing = !isThere(folder);
            var isTwice = !seen.Add(Path.TrimEndingDirectorySeparator(folder));
            missing += isMissing ? 1 : 0;

            rows.Add(new(string.Create(CultureInfo.InvariantCulture, $"{id} {i} {parts[i]}"), parts[i])
            {
                // At the end of the row, where a long path can't push it out of sight.
                Value = isMissing ? "missing" : isTwice ? "there twice" : null,
                Detail = folder == parts[i] ? null : folder,
                Main = new DoAction("Remove", () => Replace(store, path!, [.. parts.Where((_, index) => index != at)], $"{parts[at]} is removed from the PATH."))
                {
                    Question = new("Remove it from the PATH?", "The folder itself stays. A terminal no longer finds the programs in it."),
                },
                More =
                [
                    new EditAction("Edit", () => FolderDraft("Edit folder", parts[at], typed => [.. parts[..at], typed, .. parts[(at + 1)..]])),
                    new EditAction("Add a folder after it", () => FolderDraft("Add folder", "", typed => [.. parts[..(at + 1)], typed, .. parts[(at + 1)..]])),
                    .. at == 0 ? Array.Empty<RowAction>() :
                    [
                        new DoAction("Move up", () => Replace(
                            store, path!, [.. parts[..(at - 1)], parts[at], parts[at - 1], .. parts[(at + 1)..]], $"{parts[at]} counts earlier now.")),
                    ],
                    .. isMissing ? Array.Empty<RowAction>() : [OpenAction.ForFolder("Open folder", folder)],
                    new CopyAction("Copy", parts[at]),
                ],
            });
        }

        return new(id, name, rows)
        {
            Note = missing switch { 0 => null, 1 => "1 folder is missing", _ => $"{missing:N0} folders are missing" },
        };

        TextDraft FolderDraft(string title, string text, Func<string, IReadOnlyList<string>> change) =>
            new(title, "", "", text, (_, typed) => FolderIn(typed) is { } folder
                ? store.Set(path!.Name, path.Value, Join(change(folder)))
                : @"Type the full path of one folder, such as C:\Tools. It can't have a ; in it.")
            {
                CanBeNamed = false,
                LineName = "Folder",
                TextHint = @"C:\Tools",
            };
    }

    /// <summary>Null when it is no full path of one folder.</summary>
    internal static string? FolderIn(string typed)
    {
        var folder = typed.Trim().Trim('"').Trim();
        return !folder.Contains(';') && Path.IsPathFullyQualified(Environment.ExpandEnvironmentVariables(folder)) ? folder : null;
    }

    private static ListSection Others(string id, string name, VariableStore store, IReadOnlyList<Variable> variables) => new(id, name,
    [
        .. variables.Where(variable => !IsPath(variable)).Select(variable => new ListRow($"{id} {variable.Name}", variable.Name)
        {
            Detail = IsSecret(variable.Name) && variable.Value.Length > 0 ? "Hidden, because it looks like a secret" : variable.Value,
            Main = new EditAction("Edit", () => Draft($"Edit {variable.Name}", store, variable)),
            More =
            [
                new CopyAction("Copy its value", variable.Value),
                new CopyAction("Copy its name", variable.Name),
                new DoAction("Delete", () => AdminChange.Result(
                    store.Set(variable.Name, variable.Value, null),
                    $"{variable.Name} is deleted.",
                    new("Undo", () => AdminChange.Result(store.Set(variable.Name, null, variable.Value), $"{variable.Name} is back.")))),
            ],
        }),
    ]);

    private static ActionResult Replace(VariableStore store, Variable path, IReadOnlyList<string> parts, string done)
    {
        var after = Join(parts);
        return AdminChange.Result(
            store.Set(path.Name, path.Value, after),
            done,
            new("Undo", () => AdminChange.Result(store.Set(path.Name, after, path.Value), "The PATH is as it was.")));
    }

    private static TextDraft Draft(string title, VariableStore store, Variable? before) =>
        new(title, before?.Name ?? "", "Such as JAVA_HOME", before?.Value ?? "", (name, value) => Save(store, before, name, value))
        {
            LineName = "Value",
            CanBeNamed = before is null,
        };

    internal static string? Save(VariableStore store, Variable? before, string typed, string value)
    {
        var name = before?.Name ?? typed.Trim();

        return name switch
        {
            "" => "Type a name.",
            _ when name.Contains('=') => "A name can't have a = in it.",
            _ when value.Length > MostLetters => "This is too long for Windows.",
            _ when before is null && store.Read().Any(variable => variable.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) =>
                $"There is a variable {name} already.",
            _ => store.Set(name, before?.Value, value),
        };
    }

    private static bool IsPath(Variable variable) => variable.Name.Equals(PathName, StringComparison.OrdinalIgnoreCase);

    internal static string[] Parts(string? path) =>
        (path ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string Join(IEnumerable<string> parts) => string.Join(';', parts);

    internal static bool IsSecret(string name) => SecretName().IsMatch(name);

    [GeneratedRegex("key|token|secret|passw|pwd|credential", RegexOptions.IgnoreCase)]
    private static partial Regex SecretName();
}
