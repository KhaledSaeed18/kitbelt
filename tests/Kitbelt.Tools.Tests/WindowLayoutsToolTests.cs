using Kitbelt.Core;
using Kitbelt.Tools.Layouts;

namespace Kitbelt.Tools.Tests;

public sealed class WindowLayoutsToolTests : IDisposable
{
    private static readonly (ScreenArea All, ScreenArea Free) Laptop = (new(0, 0, 1366, 768), new(0, 0, 1366, 720));
    private static readonly (ScreenArea All, ScreenArea Free) Large = (new(1366, -1391, 3840, 2160), new(1366, -1391, 3840, 2064));

    private readonly string _folder = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    private LayoutFile File => new(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void The_usual_places_can_be_written_and_read() =>
        Assert.Equal(WindowPlace.Usual, WindowPlace.Read(WindowPlace.Write(WindowPlace.Usual)).Places);

    [Theory]
    [InlineData("Left half: 0 0 50", "four numbers")]
    [InlineData("0 0 50 100", "needs a name")]
    [InlineData("Big: 60 0 50 100", "doesn't fit")]
    [InlineData("Nothing: 0 0 0 100", "doesn't fit")]
    [InlineData("A: 0 0 50 100\na: 50 0 50 100", "two places")]
    [InlineData("A: 0 0 50 1e2", "four numbers")]
    public void Says_what_is_wrong_with_a_place(string text, string part) => Assert.Contains(part, WindowPlace.Read(text).Problem);

    [Fact]
    public void Places_next_to_each_other_leave_no_gap()
    {
        var (thirds, _) = WindowPlace.Read("a: 0% 0% 33.3% 100%\nb: 33.3 0 33.4 100\nc: 66.7 0 33.3 100");
        var areas = thirds.Select(place => place.On(Laptop.Free)).ToArray();

        Assert.Equal((areas[0].Right, areas[1].Right), (areas[1].Left, areas[2].Left));
        Assert.Equal((0, 1366, 720), (areas[0].Left, areas[2].Right, areas[0].Height));
    }

    [Theory]
    [InlineData(100, 50, 801, 601)]
    [InlineData(-8, -8, 1382, 736)]
    [InlineData(1, 1, 1, 1)]
    public void A_place_on_the_same_screen_is_the_same_to_the_pixel(int left, int top, int width, int height)
    {
        var area = new ScreenArea(left, top, width, height);
        var place = WindowPlace.Of(area, Large.Free);

        Assert.Equal(area, place.On(Large.Free));
    }

    [Fact]
    public void A_window_goes_to_its_screen_or_else_to_the_main_one()
    {
        var saved = new SavedWindow { Place = [50, 0, 50, 100], Screen = [1366, -1391, 3840, 2160] };
        var moved = (All: new ScreenArea(-3840, 0, 3840, 2160), Free: new ScreenArea(-3840, 0, 3840, 2064));

        Assert.Equal(new(1366 + 1920, -1391, 1920, 2064), saved.On([Laptop, Large]));
        Assert.Equal(new(-1920, 0, 1920, 2064), saved.On([Laptop, moved]));
        Assert.Equal(new(683, 0, 683, 720), saved.On([Laptop]));
    }

    [Fact]
    public void Finds_the_screen_with_the_largest_part()
    {
        Assert.Equal(Laptop, WindowLayoutsTool.ScreenOf(new(1000, 0, 500, 500), [Laptop, Large]));
        Assert.Equal(Large, WindowLayoutsTool.ScreenOf(new(1300, -500, 500, 500), [Laptop, Large]));
    }

    [Fact]
    public void Finds_windows_by_their_title_first_and_then_by_their_app()
    {
        SavedWindow Saved(string program, string title) => new() { Program = program, Title = title, Place = [0, 0, 50, 50], Screen = [0, 0, 1, 1] };
        OpenWindow Open(nint handle, string program, string title) => new(handle, title, program, false, WindowState.Normal);

        var pairs = WindowLayoutsTool.Match(
            [Saved("code.exe", "old name"), Saved("Code.exe", "shop"), Saved("Chat.exe", "Chat"), Saved("Code.exe", "third")],
            [Open(1, "Code.exe", "shop"), Open(2, "Code.exe", "board"), Open(3, "Notes.exe", "Chat")]);

        Assert.Equal([2, 1, null, null], pairs.Select(pair => (int?)pair.Open?.Handle));
    }

    [Fact]
    public void Says_which_apps_are_not_open()
    {
        SavedWindow[] saved = [new() { Program = "Chat.exe", Place = [0, 0, 50, 50], Screen = [0, 0, 1, 1] }];

        var result = WindowLayoutsTool.Restore("Work", saved, [], [Laptop]);

        Assert.False(result.Worked);
        Assert.Equal("No window of Work is back. Not open: Chat.", result.Message);
    }

    [Fact]
    public void Saves_deletes_and_brings_back_a_layout()
    {
        Write("""{ "layouts": { "Work": [ { "program": "Chat.exe", "title": "Käse", "place": [0, 0, 50, 50], "screen": [0, 0, 1366, 768], "state": "Maximized" } ] } }""");

        Assert.Contains("already", WindowLayoutsTool.Save("work", [], [Laptop], File, isNew: true));
        Assert.Contains("name", WindowLayoutsTool.Save(" ", [], [Laptop], File, isNew: true));

        var row = Row();
        Assert.Equal(("Work", "1 window: Chat"), (row.Name, row.Detail));

        var result = row.More.OfType<DoAction>().Single(action => action.Name == "Delete").Run();
        Assert.Empty(File.Read().Layouts);
        Assert.True(result.Next!.Run().Worked);

        var window = File.Read().Layouts["Work"].Single();
        Assert.Equal(("Käse", WindowState.Maximized), (window.Title, window.State));
        Assert.Contains("Käse", System.IO.File.ReadAllText(Path.Combine(_folder, "windows.json")));
    }

    [Fact]
    public void A_file_with_a_mistake_is_never_overwritten()
    {
        Write("{ not json");

        Assert.Equal("Open file", Row().Main!.Name);
        Assert.Contains("can't be read", File.Change(settings => settings));
        Assert.Equal(WindowPlace.Usual, File.Places());
        Assert.Equal("{ not json", System.IO.File.ReadAllText(Path.Combine(_folder, "windows.json")));
    }

    [Fact]
    public void Places_written_by_hand_with_a_mistake_do_not_count()
    {
        Write("""{ "places": ["Left: 0 0 50"] }""");
        Assert.Equal(WindowPlace.Usual, File.Places());

        Write("""{ "places": ["Left: 0 0 40 100"] }""");
        Assert.Equal(new WindowPlace("Left", 0, 0, 40, 100), Assert.Single(File.Places()));
    }

    private ListRow Row() => WindowLayoutsTool.List([], File).Single().Rows.Single();

    private void Write(string text) => System.IO.File.WriteAllText(Path.Combine(_folder, "windows.json"), text);
}
