using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public sealed class JsonFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"kitbelt-{Guid.NewGuid():N}");
    private readonly JsonFile<Settings> _file;

    public JsonFileTests() => _file = NewFile();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Starts_with_the_defaults_when_there_is_no_file()
    {
        _file.Load();

        Assert.Null(_file.Problem);
        Assert.Equal("Ctrl+Alt+K", _file.Value.Shortcut);
        Assert.Empty(_file.Value.Pinned);
    }

    [Fact]
    public void Remembers_what_was_saved()
    {
        _file.Save(new Settings { Shortcut = "Alt+Space", Pinned = ["dice", "tea-timer"] });

        var again = NewFile();
        again.Load();

        Assert.Equal("Alt+Space", again.Value.Shortcut);
        Assert.Equal(["dice", "tea-timer"], again.Value.Pinned);
        Assert.Equal(["settings.json"], Directory.GetFiles(_folder).Select(Path.GetFileName));
    }

    [Fact]
    public void Saves_again_after_the_file_was_in_use()
    {
        _file.Save(new Settings { Shortcut = "Alt+1" });

        using (File.Open(_file.Path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            _file.Save(new Settings { Shortcut = "Alt+2" });
            Assert.NotNull(_file.Problem);
        }

        _file.Save(new Settings { Shortcut = "Alt+3" });

        Assert.Null(_file.Problem);
        Assert.Contains("Alt+3", File.ReadAllText(_file.Path));
    }

    [Fact]
    public void Does_not_overwrite_a_file_it_could_not_read()
    {
        Write("""{ "shortcut": "Alt+1" }""");

        using (File.Open(_file.Path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            _file.Load();
        }

        Assert.True(_file.IsInUse);
        _file.Save(new Settings());
        Assert.Contains("Alt+1", File.ReadAllText(_file.Path));

        Assert.True(_file.Load());
        Assert.False(_file.IsInUse);
        Assert.Equal("Alt+1", _file.Value.Shortcut);
    }

    [Fact]
    public void Starts_over_when_a_file_that_nobody_edits_is_broken()
    {
        Write("{ half a fi");
        var file = new JsonFile<Settings>(_file.Path, SettingsJson.Readable.Settings, isEdited: false);
        file.Load();
        file.Save(new Settings { Shortcut = "Alt+1" });

        Assert.Null(file.Problem);
        Assert.Contains("Alt+1", File.ReadAllText(_file.Path));
    }

    [Fact]
    public void Starts_with_windows_only_when_asked_to()
    {
        Write("""{ "shortcut": "" }""");
        _file.Load();
        Assert.False(_file.Value.StartWithWindows);

        Write("""{ "startWithWindows": true }""");
        _file.Load();
        Assert.True(_file.Value.StartWithWindows);
    }

    [Fact]
    public void Writes_a_shortcut_the_way_people_read_it()
    {
        _file.Save(new Settings());

        Assert.Contains("\"Ctrl+Alt+K\"", File.ReadAllText(_file.Path));
    }

    [Fact]
    public void Notices_an_edit_but_not_its_own_writing()
    {
        _file.Save(new Settings());
        Assert.False(_file.Load());

        Write("""{ "shortcut": "Ctrl+Alt+J" } // my favorite""");

        Assert.True(_file.Load());
        Assert.Equal("Ctrl+Alt+J", _file.Value.Shortcut);
        Assert.False(_file.Load());
    }

    [Theory]
    [InlineData("""{ "shortcut": """)]
    [InlineData("""{ "pinned": null }""")]
    [InlineData("""{ "pinned": "dice" }""")]
    public void Keeps_a_broken_file_and_the_last_settings(string broken)
    {
        _file.Save(new Settings { Pinned = ["dice"] });
        Write(broken);

        Assert.True(_file.Load());
        Assert.NotNull(_file.Problem);
        Assert.Equal(["dice"], _file.Value.Pinned);

        _file.Save(_file.Value with { Pinned = [] });
        Assert.Equal(broken, File.ReadAllText(_file.Path));
    }

    [Fact]
    public void Says_where_the_mistake_is()
    {
        Write("{\n  \"shortcut\": \"Ctrl+Alt+J\",\n  \"pinned\": 7\n}");
        _file.Load();

        Assert.Contains("line 3", _file.Problem);
    }

    [Fact]
    public void Works_again_once_the_file_is_repaired()
    {
        Write("oops");
        _file.Load();
        Write("""{ "shortcut": "Ctrl+Alt+J" }""");

        Assert.True(_file.Load());
        Assert.Null(_file.Problem);
        Assert.Equal("Ctrl+Alt+J", _file.Value.Shortcut);
    }

    [Fact]
    public void Keeps_entries_it_does_not_know()
    {
        Write("""{ "shortcut": "Ctrl+Alt+J", "fromTheFuture": { "color": "orange" } }""");
        _file.Load();
        _file.Save(_file.Value with { Pinned = ["dice"] });

        Assert.Contains("orange", File.ReadAllText(_file.Path));
    }

    private JsonFile<Settings> NewFile() =>
        new(Path.Combine(_folder, "settings.json"), SettingsJson.Readable.Settings);

    private void Write(string text)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_file.Path, text);
    }
}
