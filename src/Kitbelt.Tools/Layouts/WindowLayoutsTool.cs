using Kitbelt.Core;
using Kitbelt.Tools.OnTop;

namespace Kitbelt.Tools.Layouts;

/// <summary>Moves the windows of other apps, keeps one in front, and puts all of them back where they were.</summary>
public static class WindowLayoutsTool
{
    public static ListTool Tool { get; } = new()
    {
        Id = "window-layouts",
        Name = "Window layouts",
        Description = "Arrange windows, and keep one in front",
        Group = ToolGroups.Everyday,
        Section = "Windows and files",
        Icon = "\uF246",
        OtherWords = ["always on top", "snap", "zones", "tiling", "arrange windows", "fancyzones", "move window", "pin window"],
        SearchHint = "Search by title, app or layout",
        IsOnlyForApp = true,
        Read = _ => List(OpenWindow.All(), File()),
        New = new EditAction("Save layout", () => new("Save where all windows are", "", "", "", (_, name) => Save(name, OpenWindow.All(), Screens(), File(), isNew: true))
        {
            CanBeNamed = false,
            LineName = "Name",
            TextHint = "Such as Work, or Two screens",
        }),
        NothingFound = typed => typed.Length == 0 ? "No windows are open." : $"No window or layout found for \"{typed}\".",
    };

    internal static IReadOnlyList<ListSection> List(IReadOnlyList<OpenWindow> windows, LayoutFile file)
    {
        var places = file.Places();
        var layouts = file.Read().Layouts;
        var hasMoreScreens = DesktopScreen.All().Count > 1;

        ListSection[] sections =
        [
            new("problem", "Can't be read", file.Problem is { } problem
                ? [new("file", "windows.json") { Detail = problem, Main = new OpenAction("Open file", file.Path) }]
                : []),
            new("windows", "Open windows", [.. windows.Select(window => Row(window, places, hasMoreScreens, file))]),
            new("layouts", "Your layouts", [.. layouts.OrderBy(layout => layout.Key, StringComparer.CurrentCultureIgnoreCase).Select(layout => Row(layout.Key, layout.Value, file))]),
        ];

        return [.. sections.Where(section => section.Rows.Count > 0)];
    }

    private static ListRow Row(OpenWindow window, IReadOnlyList<WindowPlace> places, bool hasMoreScreens, LayoutFile file) =>
        new($"window {window.Handle}", window.Title)
        {
            Detail = window.Program,
            Value = window.StaysInFront ? "In front" : window.State == WindowState.Minimized ? "Minimized" : null,
            Main = window.StaysInFront
                ? Do("Release", () => window.KeepInFront(false), $"{window.Title} doesn't stay in front anymore.")
                : Do("Keep in front", () => window.KeepInFront(true), $"{window.Title} stays in front."),
            More =
            [
                .. places.Select(place => Do(place.Name, () => Move(window, place), $"{window.Title} is at {place.Name}.")),
                .. hasMoreScreens
                    ? [Do("Next screen", () => MoveToNext(window), $"{window.Title} is on the next screen.")]
                    : Array.Empty<RowAction>(),
                new EditAction("Edit places", () => new("Places for windows", "", "", WindowPlace.Write(places), (_, text) => SavePlaces(text, file))
                {
                    CanBeNamed = false,
                    TextName = "Name: left, top, width and height, in percent",
                    TextHint = WindowPlace.Write(WindowPlace.Usual),
                }),
            ],
        };

    private static ListRow Row(string name, SavedWindow[] windows, LayoutFile file) =>
        new($"layout {name}", name)
        {
            Detail = $"{(windows.Length == 1 ? "1 window" : $"{windows.Length} windows")}: "
                + string.Join(", ", windows.Select(window => Path.GetFileNameWithoutExtension(window.Program)).Distinct()),
            Main = new DoAction("Restore", () => Restore(name, windows, OpenWindow.All(), Screens())),
            More =
            [
                Do("Save again", () => Save(name, OpenWindow.All(), Screens(), file, isNew: false), $"{name} is how the windows are now."),
                new DoAction("Delete", () => Set(name, null, file) is { } problem
                    ? new(problem, Worked: false)
                    : new($"{name} is deleted.", Worked: true) { Next = Do("Undo", () => Set(name, windows, file), $"{name} is back.") }),
            ],
        };

    private static DoAction Do(string name, Func<string?> run, string done) =>
        new(name, () => run() is { } problem ? new(problem, Worked: false) : new(done, Worked: true));

    private static string? Move(OpenWindow window, WindowPlace place) => window.MoveTo(place.On(ScreenOf(window, Screens()).Free));

    /// <summary>It takes the same part of the next screen as of this one.</summary>
    private static string? MoveToNext(OpenWindow window)
    {
        var screens = Screens();
        var now = ScreenOf(window, screens);
        var next = screens[(screens.ToList().IndexOf(now) + 1) % screens.Count];

        return window.Area is { } area ? window.MoveTo(WindowPlace.Of(area, now.Free).On(next.Free), window.State) : $"{window.Title} is closed.";
    }

    private static string? SavePlaces(string text, LayoutFile file)
    {
        var (places, problem) = WindowPlace.Read(text);
        return problem ?? file.Change(before => before with
        {
            // Without any, the usual ones are back.
            Places = places.Count == 0 ? null : WindowPlace.Write(places).Split('\n'),
        });
    }

    internal static string? Save(
        string typed, IReadOnlyList<OpenWindow> windows, IReadOnlyList<(ScreenArea All, ScreenArea Free)> screens, LayoutFile file, bool isNew)
    {
        var name = typed.Trim();

        if (name.Length == 0)
        {
            return "Type a name for the layout.";
        }

        if (isNew && file.Read().Layouts.Keys.Any(other => other.Equals(name, StringComparison.CurrentCultureIgnoreCase)))
        {
            return $"There is already a layout with the name {name}. Its menu can save it again.";
        }

        return windows.Count == 0 ? "No windows are open." : Set(name, [.. windows.Select(window => Remember(window, screens)).OfType<SavedWindow>()], file);
    }

    private static string? Set(string name, SavedWindow[]? windows, LayoutFile file) =>
        file.Change(before =>
        {
            var layouts = new Dictionary<string, SavedWindow[]>(before.Layouts);
            layouts.Remove(name);

            if (windows is not null)
            {
                layouts[name] = windows;
            }

            return before with { Layouts = layouts };
        });

    private static SavedWindow? Remember(OpenWindow window, IReadOnlyList<(ScreenArea All, ScreenArea Free)> screens)
    {
        if (window.Area is not { } area)
        {
            return null;
        }

        var screen = ScreenOf(window, screens);
        var place = WindowPlace.Of(area, screen.Free);

        return new()
        {
            Program = window.Program,
            Title = window.Title,
            State = window.State,
            Place = [place.Left, place.Top, place.Width, place.Height],
            Screen = [screen.All.Left, screen.All.Top, screen.All.Width, screen.All.Height],
        };
    }

    internal static ActionResult Restore(
        string name, IReadOnlyList<SavedWindow> saved, IReadOnlyList<OpenWindow> open, IReadOnlyList<(ScreenArea All, ScreenArea Free)> screens)
    {
        var pairs = Match([.. saved.Where(window => window.IsComplete)], open);

        // From the back to the front, so the same window is in front in the end.
        var problems = pairs.Reverse().Where(pair => pair.Open is not null).Select(pair => pair.Open!.MoveTo(pair.Saved.On(screens), pair.Saved.State)).OfType<string>().ToArray();
        var missing = pairs.Where(pair => pair.Open is null).Select(pair => Path.GetFileNameWithoutExtension(pair.Saved.Program)).Distinct().ToArray();
        var moved = pairs.Count(pair => pair.Open is not null) - problems.Length;

        var said = moved switch
        {
            0 => $"No window of {name} is back.",
            1 => $"{name}: 1 window is back.",
            _ => $"{name}: {moved} windows are back.",
        };

        return new(
            string.Join(' ', [said, .. problems, .. missing.Length == 0 ? Array.Empty<string>() : [$"Not open: {string.Join(", ", missing)}."]]),
            Worked: moved > 0 && problems.Length == 0);
    }

    /// <summary>
    /// Finds each saved window again. The title says which one of an app it is, but titles change, so any other
    /// window of the same app will do.
    /// </summary>
    internal static IReadOnlyList<(SavedWindow Saved, OpenWindow? Open)> Match(IReadOnlyList<SavedWindow> saved, IReadOnlyList<OpenWindow> open)
    {
        var free = open.ToList();
        var found = new OpenWindow?[saved.Count];

        foreach (var isSameTitle in new[] { true, false })
        {
            for (var index = 0; index < saved.Count; index++)
            {
                if (found[index] is null
                    && free.Find(window => window.Program.Equals(saved[index].Program, StringComparison.OrdinalIgnoreCase)
                        && (!isSameTitle || window.Title == saved[index].Title)) is { } match)
                {
                    found[index] = match;
                    free.Remove(match);
                }
            }
        }

        return [.. saved.Zip(found)];
    }

    private static IReadOnlyList<(ScreenArea All, ScreenArea Free)> Screens() => [.. DesktopScreen.All().Select(screen => (screen.Area, screen.Free))];

    private static (ScreenArea All, ScreenArea Free) ScreenOf(OpenWindow window, IReadOnlyList<(ScreenArea All, ScreenArea Free)> screens) =>
        window.Seen is { } area ? ScreenOf(area, screens) : screens[0];

    /// <summary>The screen that shows most of it.</summary>
    internal static (ScreenArea All, ScreenArea Free) ScreenOf(ScreenArea area, IReadOnlyList<(ScreenArea All, ScreenArea Free)> screens) =>
        screens.MaxBy(screen =>
            Math.Max(0L, Math.Min(area.Right, screen.All.Right) - Math.Max(area.Left, screen.All.Left))
            * Math.Max(0L, Math.Min(area.Bottom, screen.All.Bottom) - Math.Max(area.Top, screen.All.Top)));

    private static LayoutFile File() => new(SettingsFolder.Current);
}
