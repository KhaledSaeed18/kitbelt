using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Tools.Agents;
using Kitbelt.Tools.Projects;

namespace Kitbelt.Tools.Copied;

/// <param name="Id">What Windows calls it.</param>
/// <param name="Text">Null for a picture.</param>
public sealed record CopiedThing(string Id, DateTime Time, string? Text);

/// <summary>The clipboard history that Windows keeps. Kitbelt has none of its own.</summary>
public interface ICopiedThings
{
    /// <summary>Everything in the history, or null while it is off. Never called on the thread of the window.</summary>
    IReadOnlyList<CopiedThing>? Read();

    /// <summary>Puts it back on the clipboard. Only called on the thread of the window.</summary>
    /// <param name="isPlain">Whether only the text counts, without colors, links and sizes.</param>
    /// <returns>Why that isn't possible, or null when it is done.</returns>
    Task<string?> Put(CopiedThing thing, bool isPlain);

    /// <summary>Takes it out of the history. Never called on the thread of the window.</summary>
    void Remove(CopiedThing thing);
}

/// <summary>Finds what was copied before, and pastes it again.</summary>
public static class CopiedTool
{
    private const string TurnedOff = "off";

    /// <summary>Only the app can ask Windows, and sets this when it starts.</summary>
    public static ICopiedThings? Source { get; set; }

    public static ListTool Tool { get; } = new()
    {
        Id = "clipboard",
        Name = "Clipboard history",
        Description = "Find and reuse what you copied",
        Group = ToolGroups.Everyday,
        Section = "At hand",
        Icon = "\uE77F",
        OtherWords = ["copied", "paste", "plain text", "paste history", "clipboard manager"],
        IsOnlyForApp = true,
        SearchHint = "Search in everything you copied",
        Read = _ => Source is { } source ? List(source, DateTime.UtcNow) : [],
        NothingFound = typed => typed.Length == 0
            ? "Nothing copied yet. What you copy in any app shows up here."
            : $"Nothing you copied has \"{typed}\" in it.",
    };

    internal static IReadOnlyList<ListSection> List(ICopiedThings source, DateTime now)
    {
        if (source.Read() is not { } things)
        {
            return
            [
                new(TurnedOff, "Off in Windows",
                [
                    new(TurnedOff, "Windows doesn't remember what you copy")
                    {
                        Detail = "Turn on Clipboard history there. Kitbelt shows it, and saves nothing itself",
                        Main = new OpenAction("Open settings", "ms-settings:clipboard"),
                    },
                ]),
            ];
        }

        return things.Count == 0 ? [] : [new("copied", "Newest first", [.. things.OrderByDescending(thing => thing.Time).Select(thing => Row(thing, source, now))])];
    }

    private static ListRow Row(CopiedThing thing, ICopiedThings source, DateTime now)
    {
        var copy = new PutAction("Copy", () => source.Put(thing, isPlain: false)) { IsPasted = false };
        var remove = new DoAction("Remove from the history", () =>
        {
            source.Remove(thing);
            return new("It is no longer in the history.", Worked: true);
        });

        return new(thing.Id, thing.Text is { } text ? NameOf(text) : "Picture")
        {
            Detail = thing.Text is null ? null : SizeOf(thing.Text),
            FoundBy = thing.Text,
            Value = ProjectsTool.Ago(thing.Time, now),
            Main = new PutAction("Paste", () => source.Put(thing, isPlain: false)),
            More = thing.Text is null
                ? [copy, remove]
                : [new PutAction("Paste as plain text", () => source.Put(thing, isPlain: true)), copy, remove],
        };
    }

    private static string NameOf(string text) => AgentFiles.Short(text) is { Length: > 0 } name ? name : "Only spaces and line breaks";

    /// <summary>Only when the first words aren't all of it.</summary>
    private static string? SizeOf(string text)
    {
        var lines = text.AsSpan().TrimEnd().Count('\n') + 1;

        return lines > 1 ? string.Create(CultureInfo.InvariantCulture, $"{lines:N0} lines, {text.Length:N0} characters")
            : AgentFiles.Short(text).EndsWith('…') ? string.Create(CultureInfo.InvariantCulture, $"{text.Length:N0} characters")
            : null;
    }
}
