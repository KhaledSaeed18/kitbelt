namespace Kitbelt.Core.Tests;

public class InstalledAppsTests
{
    [Fact]
    public void Finds_the_apps_of_this_PC()
    {
        var apps = InstalledApps.Read();

        Assert.NotEmpty(apps);
        Assert.All(apps, app => Assert.False(string.IsNullOrWhiteSpace(app.Id)));
        Assert.Equal(apps.Select(app => app.Name).Distinct(StringComparer.CurrentCultureIgnoreCase), apps.Select(app => app.Name));
    }

    [Theory]
    [InlineData("Uninstall Chess", @"C:\Chess\remove.exe")]
    [InlineData("Chess on the web", "https://chess.example")]
    [InlineData("Chess manual", @"{6D809377-6AF0-444B-8957-A3773F02200E}\Chess\manual.pdf")]
    [InlineData("", "chess")]
    public void Leaves_out_what_is_no_app(string name, string id) =>
        Assert.Equal(["Chess"], InstalledApps.Clean([new(name, id), new("Chess", @"C:\Chess\chess.exe")]).Select(app => app.Name));
}
