using System.Text;
using Kitbelt.Core;
using Kitbelt.Tools.Android;

namespace Kitbelt.Tools.Tests;

public class AndroidToolTests
{
    private const string Devices = """
        List of devices attached
        R58M42            device product:beyond1 model:Pixel_9_Pro device:beyond1 transport_id:1
        emulator-5554     offline transport_id:2
        192.168.1.20:5555 unauthorized transport_id:3
        """;

    private static readonly Dictionary<string, string> Defaults = DeviceLogsTool.Tool.Options.ToDictionary(option => option.Id, option => option.Choices[0]);

    [Fact]
    public void Shows_each_device_and_what_it_needs()
    {
        var adb = Fake((words) => words.Contains("--list") ? "UsbFfs tcp:8081 tcp:3000" : words.Contains("shell") ? "16\n36" : "");

        var sections = AndroidTool.List(adb, "", scrcpy: null).Sections;

        Assert.Equal(["Pixel 9 Pro", "emulator-5554", "192.168.1.20:5555"], sections.Select(section => section.Name));
        Assert.Equal(["Android 16, API 36: ", "localhost:8081: "], sections[0].Rows.Select(row => $"{row.Name}: {row.Mark}"));
        Assert.Contains("port 3000", sections[0].Rows[1].Detail, StringComparison.Ordinal);
        Assert.Equal("offline", sections[1].Rows[0].Mark);
        Assert.Equal("not allowed yet", sections[2].Rows[0].Mark);
        Assert.DoesNotContain(sections[0].Rows[0].More, action => action.Name.StartsWith("Mirror", StringComparison.Ordinal));
        Assert.Empty(AndroidTool.List(adb, "nothing like it", null).Sections);
    }

    [Fact]
    public void Installs_a_file_that_was_dropped()
    {
        var folder = Directory.CreateTempSubdirectory("kitbelt-");

        try
        {
            var path = Path.Combine(folder.FullName, "shop.apk");
            File.WriteAllText(path, "");
            var ran = new List<string>();
            var adb = Fake(words =>
            {
                ran.Add(string.Join(' ', words));
                return "Success";
            });

            var row = Assert.Single(Assert.Single(AndroidTool.List(adb, $"\"{path}\"", null).Sections).Rows);
            Assert.True(Assert.IsType<DoAction>(row.Main).Run().Worked);
            Assert.Equal($"-s R58M42 install -r {path}", ran[^1]);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("192.168.1.20:37123", "", "connected to 192.168.1.20:37123", null)]
    [InlineData("192.168.1.20:37123", "123456", "Successfully paired to it", null)]
    [InlineData("192.168.1.20:37123", "", "failed to connect to it", "failed to connect to it")]
    [InlineData("192.168.1.20", "", "", "Type the address with its port, such as 192.168.1.20:37123.")]
    [InlineData("-s:1", "", "", "Type the address with its port, such as 192.168.1.20:37123.")]
    public void Connects_over_the_network(string address, string code, string says, string? problem) =>
        Assert.Equal(problem, AndroidTool.Connect(Fake(_ => says), address, code));

    [Fact]
    public void Says_which_app_opens_a_link()
    {
        var ran = new List<string>();
        var adb = Fake(words =>
        {
            ran.Add(words[^1]);
            return words[^1].Contains("resolve", StringComparison.Ordinal) ? "priority=0 preferredOrder=0\ncom.shop/.MainActivity" : "Status: ok";
        });

        var row = Assert.Single(Assert.Single(DeepLinksTool.List(adb, "shop://items/5?a=1&b=it's", []).Sections).Rows);

        Assert.Equal("Opens in com.shop", row.Detail);
        Assert.True(Assert.IsType<DoAction>(row.Main).Run().Worked);
        // Neither & nor ' may reach the shell of the device as a sign of its own.
        Assert.EndsWith("-d 'shop://items/5?a=1&b=it'\\''s'", ran[^1], StringComparison.Ordinal);

        Assert.Empty(DeepLinksTool.List(adb, "shop", []).Sections);
        Assert.Null(DeepLinksTool.Resolve("No activity found"));
        Assert.Null(Assert.Single(DeepLinksTool.List(Fake(_ => "No activity found"), "shop://a", []).Sections).Rows[0].Main);
    }

    [Fact]
    public void Shows_the_log_of_the_app_in_front()
    {
        var log = new LogReader(null);
        log.Take("--------- beginning of main");
        log.Take("12-27 14:05:09.123  4242  4250 I Shop    : started: now");
        log.Take("12-27 14:05:10.001   999   999 E Other   : not this one");
        log.Take("12-27 14:05:11.500  4242  4242 E AndroidRuntime: FATAL EXCEPTION: main");
        log.Take("12-27 14:05:11.500  4242  4242 E AndroidRuntime: Process: com.shop, PID: 4242");
        log.Take("12-27 14:05:11.501  4242  4242 E AndroidRuntime: \tat com.shop.Cart.add(Cart.kt:12)");
        log.Take("12-27 14:05:12.000  4300  4300 W Sync    : slow");

        var adb = Fake(words => words.Contains("shell")
            ? "  topResumedActivity=ActivityRecord{1a2b u0 com.shop/.MainActivity t12}\n  PID NAME\n 4242 com.shop\n 4300 com.shop:sync\n 999 com.shopping"
            : "");

        var section = Assert.Single(DeviceLogsTool.List(adb, "", Defaults, _ => log).Sections);
        Assert.Equal("com.shop", section.Name);
        Assert.Equal(["14:05:12 warning slow", "14:05:11 error FATAL EXCEPTION: main", "14:05:09  started: now"], section.Rows.Select(row => $"{row.Value} {row.Mark} {row.Name}"));
        Assert.EndsWith("Cart.kt:12)", Assert.IsType<CopyAction>(section.Rows[1].Main).Text, StringComparison.Ordinal);

        Assert.Single(Assert.Single(DeviceLogsTool.List(adb, "fatal", Defaults, _ => log).Sections).Rows);
        Assert.Equal(2, DeviceLogsTool.List(adb, "", new Dictionary<string, string>(Defaults) { ["from"] = "All apps", ["level"] = "Only errors" }, _ => log).Sections[0].Rows.Count);
    }

    /// <param name="answer">What adb writes for anything but the list of devices.</param>
    private static Adb Fake(Func<IReadOnlyList<string>, string> answer) =>
        new((words, _) => new(Encoding.UTF8.GetBytes(words[0] == "devices" ? Devices : answer(words)), "", 0));
}
