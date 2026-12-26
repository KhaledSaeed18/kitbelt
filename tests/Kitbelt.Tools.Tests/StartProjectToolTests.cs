using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Start;

namespace Kitbelt.Tools.Tests;

public sealed class StartProjectToolTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("kitbelt-start ü ").FullName;
    private readonly DateTime _now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private Project Shop => new(Directory.CreateDirectory(Path.Combine(_folder, "shop")).FullName);

    private StartFile StartFile => new(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Tells_what_each_line_is()
    {
        Directory.CreateDirectory(Path.Combine(Shop.Folder, "docs"));
        var lines = StartLine.ReadAll(
            [
                "zed .", "code.cmd .", "\"C:\\Program Files\\Zed\\bin\\zed.exe\" .", "zed . && npm run dev",
                "npm run dev", "docs", "node_modules\\.bin\\vite", ".\\serve.cmd",
                ".", "./docs", $"\"{_folder}\"",
                "http://localhost:5173", "HTTPS://example.com/a b", "file:///C:/Windows", "ms-settings:display",
            ], Shop.Folder);

        Assert.Equal(
            [
                StartKind.Editor, StartKind.Editor, StartKind.Editor, StartKind.Command,
                StartKind.Command, StartKind.Command, StartKind.Command, StartKind.Command,
                StartKind.Folder, StartKind.Folder, StartKind.Folder,
                StartKind.Address, StartKind.Address, StartKind.Command, StartKind.Command,
            ],
            lines.Select(line => line.Kind));
        Assert.Equal(Path.Combine(Shop.Folder, "docs"), lines[9].Text);
        Assert.Equal("https://example.com/a%20b", lines[12].Text);
    }

    [Fact]
    public void Suggests_the_editor_and_the_server()
    {
        Assert.Equal(["."], Ideas());
        Assert.Equal(["zed ."], Ideas("code.cmd", "zed.exe"));

        Write("package.json", """{ "scripts": { "start": "node .", "dev": "vite" } }""");
        Assert.Equal(["code .", "npm run dev"], Ideas("code.cmd"));

        Write("pnpm-lock.yaml", "");
        Write("package.json", """{ "scripts": { "start": "node ." } }""");
        Assert.Equal([".", "pnpm run start"], Ideas());

        Write("package.json", """{ "scripts": [] }""");
        Assert.Equal(["."], Ideas());

        Write("package.json", "{ broken");
        Write("manage.py", "");
        Assert.Equal([".", "python manage.py runserver"], Ideas());

        string[] Ideas(params string[] installed) => [.. StartIdeas.For(Shop.Folder, installed.Contains)];
    }

    [Fact]
    public void Keeps_the_lines_of_each_project()
    {
        var other = new Project(Path.Combine(_folder, "other"));

        Assert.Null(StartProjectTool.Save(Shop, "  zed .\r\n\r\nnode \"a b.js\" && echo ü\n", StartFile));
        Assert.Null(StartProjectTool.Save(other, "npm start", StartFile));
        Assert.Equal(["zed .", "node \"a b.js\" && echo ü"], Lines(Shop));
        Assert.Contains("&& echo ü", File.ReadAllText(StartFile.Path));

        Assert.Null(StartProjectTool.Save(Shop, " \n", StartFile));
        Assert.Empty(Lines(Shop));
        Assert.Equal(["npm start"], Lines(other));
    }

    [Fact]
    public void Finds_a_folder_that_was_written_by_hand()
    {
        File.WriteAllText(StartFile.Path, $$"""{ "{{Shop.Folder.ToUpperInvariant().Replace('\\', '/')}}/": ["a\nb"], } // mine""");

        Assert.Equal(["a", "b"], Lines(Shop));

        // It stays one entry.
        Assert.Null(StartProjectTool.Save(Shop, "c", StartFile));
        Assert.Equal(["c"], Lines(Shop));
        Assert.DoesNotContain("KITBELT", File.ReadAllText(StartFile.Path));
    }

    [Theory]
    [InlineData("{ broken")]
    [InlineData("[]")]
    [InlineData("""{ "C:\\code": "npm start" }""")]
    public void Never_overwrites_a_file_with_a_mistake(string text)
    {
        File.WriteAllText(StartFile.Path, text);

        Assert.StartsWith("start.json can't be read.", StartProjectTool.Save(Shop, "zed .", StartFile));
        Assert.Equal(text, File.ReadAllText(StartFile.Path));
        Assert.Equal(["Can't be read: start.json", "Nothing chosen yet: shop"], List());
    }

    [Fact]
    public void Takes_null_for_nothing()
    {
        File.WriteAllText(StartFile.Path, $$"""{ "{{Shop.Folder.Replace(@"\", @"\\")}}": null, "C:\\code": [null, "a"] }""");

        Assert.Empty(Lines(Shop));
        Assert.Equal(["a"], Lines(new(@"C:\code")));
    }

    [Fact]
    public void Shows_what_can_be_started_first()
    {
        Assert.Equal(["Nothing chosen yet: shop"], List());
        StartProjectTool.Save(Shop, "zed .\nnpm run dev", StartFile);
        Assert.Equal(["Ready to start: shop"], List());

        var row = StartProjectTool.List([new(Shop, _now)], StartFile, _now)[0].Rows[0];
        Assert.Equal("zed .   npm run dev", row.Detail);
        Assert.Equal("Start", row.Main!.Name);
        Assert.Equal(["Change what starts", "Open folder", "Copy its path"], row.More.Select(action => action.Name));

        var draft = ((EditAction)row.More[0]).Start();
        Assert.Equal("zed .\nnpm run dev", draft.Text);
        Assert.False(draft.CanBeNamed);
        Assert.Null(draft.Save("", "zed ."));
        Assert.Equal(["zed ."], Lines(Shop));
    }

    [Fact]
    public void Refuses_what_can_only_be_a_mistake()
    {
        Assert.NotNull(StartProjectTool.Save(Shop, string.Join('\n', Enumerable.Repeat("a", 21)), StartFile));
        Assert.NotNull(StartProjectTool.Save(Shop, new string('a', 2001), StartFile));
        Assert.False(File.Exists(StartFile.Path));
    }

    [Fact]
    public void Says_when_an_editor_does_not_work()
    {
        Assert.Null(Starter.OpenEditor("where.exe /q cmd", Shop.Folder));
        Assert.Contains("doesn't work", Starter.OpenEditor("where /q no-such-program", Shop.Folder));
        Assert.Contains("isn't installed", Starter.OpenEditor("no-such-editor .", Shop.Folder));

        // A project could have a file with the name of an editor.
        File.WriteAllText(Path.Combine(Shop.Folder, "zed-of-project.cmd"), "@exit 0");
        Assert.Contains("isn't installed", Starter.OpenEditor("zed-of-project .", Shop.Folder));
        Assert.Contains("isn't installed", Starter.OpenEditor("zed-of-project.cmd", Shop.Folder));
        Assert.Null(Starter.OpenEditor(".\\zed-of-project.cmd .", Shop.Folder));
    }

    [Theory]
    [InlineData("http://localhost:5173", true)]
    [InlineData("http://127.0.0.1", true)]
    [InlineData("http://[::1]:80/a", true)]
    [InlineData("http://shop.localhost:3000", true)]
    [InlineData("https://example.com", false)]
    [InlineData("https://localhost.example.com", false)]
    public void Waits_only_for_a_server_on_this_pc(string address, bool isHere) => Assert.Equal(isHere, Starter.IsHere(new(address)));

    private IReadOnlyList<string> Lines(Project project)
    {
        var file = StartFile;
        file.Load();
        return file.LinesOf(project.Folder);
    }

    private string[] List() =>
        [.. StartProjectTool.List([new(Shop, _now)], StartFile, _now).Select(section => $"{section.Name}: {string.Join(", ", section.Rows.Select(row => row.Name))}")];

    private void Write(string name, string text) => File.WriteAllText(Path.Combine(Shop.Folder, name), text);
}
