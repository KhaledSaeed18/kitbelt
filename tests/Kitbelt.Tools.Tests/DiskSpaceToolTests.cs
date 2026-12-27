using System.Diagnostics;
using Kitbelt.Core;
using Kitbelt.Tools.Disk;

namespace Kitbelt.Tools.Tests;

public sealed class DiskSpaceToolTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private readonly string _root = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Shows_the_largest_first_and_leaves_out_what_is_tiny()
    {
        DiskPlace[] caches = [new("pip", @"C:\pip", ""), new("npm", @"C:\npm", ""), new("uv", @"C:\uv", ""), new("Yarn", @"C:\yarn", "")];
        var sizes = new Dictionary<string, long?> { [@"C:\pip"] = 5 << 20, [@"C:\npm"] = 9 << 20, [@"C:\uv"] = 100, [@"C:\yarn"] = null };

        var section = Assert.Single(DiskSpaceTool.List(caches, [], folder => sizes[folder], new Dictionary<string, DateTime?>(), Now));

        Assert.Equal(["npm 9 MB", "pip 5 MB", "Yarn measuring"], section.Rows.Select(row => $"{row.Name} {row.Value}"));
        Assert.Equal("14 MB so far, 1 still to measure", section.Note);
        Assert.NotNull(Assert.IsType<DoAction>(section.Rows[0].Main).Question);
        Assert.Null(section.Rows[2].Main);
    }

    [Fact]
    public void Says_when_a_project_was_last_used()
    {
        DiskPlace[] places = [new("node_modules", @"C:\code\shop\node_modules", "") { Project = @"C:\code\shop" }];
        var used = new Dictionary<string, DateTime?> { [@"C:\code\shop"] = Now.AddDays(-100) };

        var row = DiskSpaceTool.List([], places, _ => 1 << 30, used, Now)[0].Rows[0];

        Assert.Equal(("node_modules", "shop", "1 GB"), (row.Name, row.Mark, row.Value));
        Assert.StartsWith(@"C:\code\shop\node_modules, last used 3 months ago", row.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Finds_a_cache_where_the_user_moved_it()
    {
        var moved = Add("moved");
        Add(@"local\pip\cache");

        var found = Caches.All(_root, Path.Combine(_root, "local"), name => name switch
        {
            "npm_config_cache" => moved,
            "UV_CACHE_DIR" => "relative",
            _ => null,
        });

        Assert.Equal([$"npm {moved}", $@"pip {_root}\local\pip\cache"], found.Select(place => $"{place.Name} {place.Folder}"));
    }

    [Fact]
    public void Finds_only_what_can_be_made_again()
    {
        AddFile(@"shop\package.json");
        Add(@"shop\node_modules\inner\node_modules");
        AddFile(@"shop\packages\web\package.json");
        Add(@"shop\packages\web\.next");
        AddFile(@"shop\src\Shop\Shop.csproj");
        Add(@"shop\src\Shop\bin");
        Add(@"shop\tools\bin");
        Add(@"shop\target");

        Assert.Equal(
            [@"node_modules", @"packages\web\.next", @"src\Shop\bin"],
            Leftovers.In(Path.Combine(_root, "shop")).Select(place => Path.GetRelativePath(Path.Combine(_root, "shop"), place.Folder)));
    }

    [Fact]
    public void Deletes_everything_but_what_a_link_leads_to()
    {
        AddFile(@"shop\package.json");
        var folder = Add(@"shop\node_modules");
        var file = AddFile(@"shop\node_modules\left\index.js");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        var kept = AddFile(@"elsewhere\kept.txt");
        Link(Path.Combine(folder, "linked"), Path.GetDirectoryName(kept)!);

        var result = FolderEmptier.Delete(Assert.Single(Leftovers.In(Path.Combine(_root, "shop"))));

        Assert.True(result.Worked, result.Message);
        Assert.False(Directory.Exists(folder));
        Assert.True(File.Exists(kept));
        Assert.True(File.Exists(Path.Combine(_root, @"shop\package.json")));
    }

    [Fact]
    public void Keeps_the_folder_of_a_cache()
    {
        var file = AddFile(@"npm\a\b.txt");
        var folder = Path.Combine(_root, "npm");

        Assert.True(FolderEmptier.Delete(new("npm", folder, "")).Worked);
        Assert.False(File.Exists(file));
        Assert.True(Directory.Exists(folder));
    }

    [Fact]
    public void Deletes_nothing_when_the_file_it_is_made_from_is_gone()
    {
        var json = AddFile(@"shop\package.json");
        var file = AddFile(@"shop\node_modules\a.js");
        var place = Assert.Single(Leftovers.In(Path.Combine(_root, "shop")));
        File.Delete(json);

        var result = FolderEmptier.Delete(place);

        Assert.False(result.Worked);
        Assert.Contains("package.json is gone", result.Message, StringComparison.Ordinal);
        Assert.True(File.Exists(file));
    }

    [Fact]
    public void Deletes_nothing_that_git_keeps()
    {
        using var repository = new Repository();
        Directory.CreateDirectory(Path.Combine(repository.Folder, "node_modules"));
        repository.Write("package.json", "{}");
        repository.Write(@"node_modules\kept.js", "");
        var place = Assert.Single(Leftovers.In(repository.Folder));

        Assert.Null(FolderEmptier.Objection(place));

        repository.Git("add", "node_modules/kept.js");
        Assert.Equal("Git keeps files of it.", FolderEmptier.Objection(place));
    }

    [Fact]
    public void Deletes_nothing_that_a_program_uses()
    {
        AddFile(@"shop\package.json");
        var folder = Add(@"shop\node_modules");
        using var other = Process.Start(new ProcessStartInfo("cmd.exe", ["/d", "/c", "echo ready & sort"])
        {
            WorkingDirectory = folder,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        })!;

        try
        {
            other.StandardOutput.ReadLine();
            Assert.Contains("cmd", FolderEmptier.Objection(Assert.Single(Leftovers.In(Path.Combine(_root, "shop")))), StringComparison.Ordinal);
        }
        finally
        {
            other.StandardInput.Close();
            other.WaitForExit();
        }
    }

    [Fact]
    public void Never_takes_a_drive_or_the_folder_of_the_user_for_a_cache()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        foreach (var folder in new[] { Path.GetPathRoot(home)!, Path.GetDirectoryName(home)!, home, home + '\\' })
        {
            Assert.Contains("holds more than that", FolderEmptier.Objection(new("npm", folder, "")), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Measures_in_the_background_and_again_after_a_change()
    {
        var measured = 0;
        var sizes = new FolderSizes((_, _) => Interlocked.Increment(ref measured) * 10, TimeSpan.FromSeconds(10));

        Assert.True(SpinWait.SpinUntil(() => sizes.Of("a") == 10, TimeSpan.FromSeconds(10)));
        Assert.Equal(10, sizes.Of("a"));

        sizes.Forget("a");
        Assert.True(SpinWait.SpinUntil(() => sizes.Of("a") == 20, TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void Stops_to_measure_when_nobody_asks_any_more()
    {
        using var stopped = new ManualResetEventSlim();
        var sizes = new FolderSizes((_, stop) =>
        {
            stop.WaitHandle.WaitOne(TimeSpan.FromSeconds(20));
            stopped.Set();
            stop.ThrowIfCancellationRequested();
            return 1;
        }, TimeSpan.FromMilliseconds(100));

        Assert.Null(sizes.Of("a"));
        Assert.True(stopped.Wait(TimeSpan.FromSeconds(10)));
    }

    /// <summary>A junction, because other links need an administrator.</summary>
    private static void Link(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", ["/d", "/c", "mklink", "/J", link, target])
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(Directory.Exists(link));
    }

    private string Add(string folder) => Directory.CreateDirectory(Path.Combine(_root, folder)).FullName;

    private string AddFile(string name)
    {
        var file = Path.Combine(Add(Path.GetDirectoryName(name)!), Path.GetFileName(name));
        File.WriteAllText(file, "content");
        return file;
    }
}
