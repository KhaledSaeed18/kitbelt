using Kitbelt.Tools.Code;

namespace Kitbelt.Tools.Tests;

public class PermissionsToolTests
{
    [Fact]
    public void Shows_every_way_to_write_it()
    {
        var result = PermissionsTool.Tool.With("755");

        Assert.Equal("Usual for programs and folders", result.Note);
        Assert.Equal(
            """
            Number    755
            Letters   rwxr-xr-x
            Words     u=rwx,go=rx
            Command   chmod 755 file

            Owner     read, write, run
            Group     read, run
            Others    read, run

            For a folder, "run" means to go into it.
            """.ReplaceLineEndings("\n"),
            result.Text);
    }

    [Theory]
    [InlineData("644", "644")]
    [InlineData("0644", "644")]
    [InlineData("4755", "4755")]
    [InlineData("chmod 600 id_ed25519", "600")]
    [InlineData("chmod -R 750 .", "750")]
    [InlineData("rw-r--r--", "644")]
    [InlineData("-rwsr-xr-x", "4755")]
    [InlineData("rwSr--r--", "4644")]
    [InlineData("drwxrwxrwt", "1777")]
    [InlineData("-rw-r--r-- 1 me me 120 Dec 27 12:00 notes.txt", "644")]
    [InlineData("-rw-r--r--@ 1 me staff 120 Dec 27 12:00 notes.txt", "644")]
    [InlineData("u=rwx,go=rx", "755")]
    [InlineData("a=r", "444")]
    [InlineData("chmod u=rw,g=r,o= file", "640")]
    [InlineData("000", "000")]
    public void Reads_each_way(string text, string number) => Assert.StartsWith($"Number    {number}\n", PermissionsTool.Tool.With(text).Text);

    [Theory]
    [InlineData("4755", "rwsr-xr-x", "u=rwxs,go=rx")]
    [InlineData("4644", "rwSr--r--", "u=rws,go=r")]
    [InlineData("1777", "rwxrwxrwt", "ug=rwx,o=rwxt")]
    [InlineData("640", "rw-r-----", "u=rw,g=r,o=")]
    public void Writes_the_special_ones(string number, string letters, string words)
    {
        var text = PermissionsTool.Tool.With(number).Text;

        Assert.Contains($"Letters   {letters}\nWords     {words}\n", text);
    }

    [Fact]
    public void Can_read_what_it_wrote()
    {
        for (var mode = 0; mode < 4096; mode++)
        {
            var lines = PermissionsTool.Tool.With(Convert.ToString(mode, 8).PadLeft(3, '0')).Text.Split('\n');

            Assert.Equal(mode, PermissionsTool.Read(lines[1][10..]));
            Assert.Equal(mode, PermissionsTool.Read(lines[2][10..]));
        }
    }

    [Theory]
    [InlineData("777", "Everybody can change it")]
    [InlineData("1777", null)]
    [InlineData("644", "Usual for files")]
    [InlineData("640", null)]
    public void Has_a_word_about_the_usual_ones(string text, string? note) => Assert.Equal(note, PermissionsTool.Tool.With(text).Note);

    [Theory]
    [InlineData("888")]
    [InlineData("75")]
    [InlineData("hello")]
    public void Says_when_it_is_none(string text) => Assert.NotNull(PermissionsTool.Tool.With(text).Problem);
}
