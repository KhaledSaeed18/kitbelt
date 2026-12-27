using Kitbelt.Core;
using Kitbelt.Tools.Hosts;

namespace Kitbelt.Tools.Tests;

/// <summary>Works on a file of its own, and never on the real one.</summary>
public sealed class HostsToolTests : IDisposable
{
    private const string Sample =
        "# Copyright (c) Microsoft\r\n#      102.54.94.97     rhino.acme.com          # source server\r\n#\t127.0.0.1       localhost\r\n\r\n"
        + "127.0.0.1\tshop.test  www.shop.test # my shop\r\n# 10.0.0.5 api.test\r\nnot an entry\r\n::1 six.test\r\n\r\n";

    private readonly string _path = Path.GetTempFileName();
    private readonly HostsFile _file;

    public HostsToolTests()
    {
        File.WriteAllText(_path, Sample);
        _file = new(_path);
    }

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void Shows_entries_and_leaves_out_what_only_explains() =>
        Assert.Equal(
            ["On: 127.0.0.1 shop.test www.shop.test, ::1 six.test", "Off: 10.0.0.5 api.test"],
            HostsTool.List(_file.Read()).Select(section => $"{section.Name}: {string.Join(", ", section.Rows.Select(row => $"{row.Mark} {row.Name}"))}"));

    [Fact]
    public void Switches_an_entry_off_and_on_and_leaves_all_else_as_it_is()
    {
        var on = _file.Read()[0];
        Assert.True(_file.Write(on.Number, on.Line, on.Switched));
        Assert.Equal(Sample.Replace("127.0.0.1\tshop", "# 127.0.0.1\tshop", StringComparison.Ordinal), File.ReadAllText(_path));

        var off = _file.Read()[0];
        Assert.False(off.IsOn);
        Assert.True(_file.Write(off.Number, off.Line, off.Switched));
        Assert.Equal(Sample, File.ReadAllText(_path));
    }

    [Fact]
    public void Adds_behind_the_last_entry_and_deletes()
    {
        Assert.True(_file.Write(null, "", "127.0.0.1 new.test"));
        Assert.Equal(Sample.Replace("six.test\r\n", "six.test\r\n127.0.0.1 new.test\r\n", StringComparison.Ordinal), File.ReadAllText(_path));

        var added = _file.Read().Single(entry => entry.Names == "new.test");
        Assert.True(_file.Write(added.Number, added.Line, ""));
        Assert.Equal(Sample, File.ReadAllText(_path));
    }

    [Theory]
    [InlineData("", "127.0.0.1 new.test\r\n")]
    [InlineData("1.1.1.1 a.test", "1.1.1.1 a.test\r\n127.0.0.1 new.test\r\n")]
    [InlineData("1.1.1.1 a.test\n", "1.1.1.1 a.test\n127.0.0.1 new.test\n")]
    public void Adds_a_line_of_its_own(string before, string after)
    {
        File.WriteAllText(_path, before);
        Assert.True(_file.Write(null, "", "127.0.0.1 new.test"));
        Assert.Equal(after, File.ReadAllText(_path));
    }

    [Fact]
    public void Changes_nothing_that_is_different_by_now_or_no_entry()
    {
        Assert.False(_file.Write(4, "127.0.0.1 shop.test", ""));
        Assert.False(_file.Write(400, "", "127.0.0.1 shop.test"));
        Assert.Throws<ArgumentException>(() => _file.Write(null, "", "anything else"));
        Assert.Throws<ArgumentException>(() => _file.Write(null, "", "127.0.0.1 a.test\r\n6.6.6.6 b.test"));
        Assert.Throws<ArgumentException>(() => _file.Write(null, "", "127.0.0.1 a.test # note\n6.6.6.6 b.test"));
        Assert.Throws<ArgumentException>(() => _file.Write(null, "", "127.0.0.1 a.test\n"));
        Assert.Equal(Sample, File.ReadAllText(_path));
    }

    [Fact]
    public void Keeps_letters_in_any_encoding()
    {
        byte[] bytes = [.. "# caf"u8, 0xE9, .. "\r\n1.1.1.1 a.test\r\n"u8];
        File.WriteAllBytes(_path, bytes);
        var entry = Assert.Single(_file.Read());

        _file.Write(entry.Number, entry.Line, entry.Switched);
        entry = Assert.Single(_file.Read());
        _file.Write(entry.Number, entry.Line, entry.Switched);

        Assert.Equal(bytes, File.ReadAllBytes(_path));
    }

    [Theory]
    [InlineData("shop.test, www.shop.test", " 127.0.0.1 ", "127.0.0.1 shop.test www.shop.test")]
    [InlineData("six.test", "::1", "::1 six.test")]
    [InlineData("https://shop.test", "127.0.0.1", null)]
    [InlineData("shop.test", "shop", null)]
    [InlineData("shop.test", "1", null)]
    [InlineData("", "127.0.0.1", null)]
    public void Checks_what_is_typed(string names, string address, string? line)
    {
        var (written, problem) = HostsTool.Line(names, address, null);

        Assert.Equal(line, written);
        Assert.Equal(line is null, problem is not null);
    }

    [Fact]
    public void Keeps_the_comment_and_the_switch_when_an_entry_is_edited()
    {
        var entries = _file.Read();

        Assert.Equal("10.0.0.1 shop.test # my shop", HostsTool.Line("shop.test", "10.0.0.1", entries[0]).Line);
        Assert.Equal("# 10.0.0.1 api.test", HostsTool.Line("api.test", "10.0.0.1", entries[1]).Line);
    }

    [Fact]
    public void Offers_to_switch() => Assert.Equal(
        ["Turn off", "Turn off", "Turn on"],
        HostsTool.List(_file.Read()).SelectMany(section => section.Rows).Select(row => Assert.IsType<DoAction>(row.Main).Name));
}
