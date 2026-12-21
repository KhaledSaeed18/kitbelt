using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class ShortcutTests
{
    [Theory]
    [InlineData("Ctrl+Alt+K", ShortcutModifiers.Ctrl | ShortcutModifiers.Alt, 'K', "Ctrl+Alt+K")]
    [InlineData("alt + control + k", ShortcutModifiers.Ctrl | ShortcutModifiers.Alt, 'K', "Ctrl+Alt+K")]
    [InlineData("Win+Shift+7", ShortcutModifiers.Win | ShortcutModifiers.Shift, '7', "Win+Shift+7")]
    [InlineData("Alt+space", ShortcutModifiers.Alt, 0x20, "Alt+Space")]
    [InlineData("Ctrl+F12", ShortcutModifiers.Ctrl, 0x7B, "Ctrl+F12")]
    public void Reads_what_people_write(string text, ShortcutModifiers modifiers, int key, string written)
    {
        var shortcut = Shortcut.Parse(text);

        Assert.Equal(new Shortcut(modifiers, key), shortcut);
        Assert.Equal(written, shortcut!.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("K")]
    [InlineData("Shift+K")]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Hyper+K")]
    [InlineData("Ctrl++K")]
    public void Refuses_what_cannot_work(string text) => Assert.Null(Shortcut.Parse(text));

    [Fact]
    public void Takes_the_keys_that_are_held()
    {
        const int comma = 0xBC;

        Assert.Equal(Shortcut.Parse("Ctrl+Alt+J"), Shortcut.From(ShortcutModifiers.Ctrl | ShortcutModifiers.Alt, 'J'));
        Assert.Null(Shortcut.From(ShortcutModifiers.Shift, 'J'));
        Assert.Null(Shortcut.From(ShortcutModifiers.Ctrl | ShortcutModifiers.Alt, comma));
    }
}
