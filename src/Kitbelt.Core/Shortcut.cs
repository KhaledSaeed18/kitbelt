namespace Kitbelt.Core;

[Flags]
public enum ShortcutModifiers
{
    // The values Windows uses for shortcuts that work everywhere.
    None = 0,
    Alt = 1,
    Ctrl = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>A key combination, written the way people write it: "Ctrl+Alt+K".</summary>
/// <param name="Key">The number Windows uses for the key.</param>
public sealed record Shortcut(ShortcutModifiers Modifiers, int Key)
{
    private static readonly Dictionary<string, int> Keys = AllKeys();

    /// <summary>Reads a shortcut, or returns null when it isn't one that can work everywhere.</summary>
    public static Shortcut? Parse(string text)
    {
        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = ShortcutModifiers.None;

        foreach (var part in parts[..^1])
        {
            var modifier = part.ToLowerInvariant() switch
            {
                "ctrl" or "control" => ShortcutModifiers.Ctrl,
                "alt" => ShortcutModifiers.Alt,
                "shift" => ShortcutModifiers.Shift,
                "win" or "windows" => ShortcutModifiers.Win,
                _ => ShortcutModifiers.None,
            };

            if (modifier == ShortcutModifiers.None)
            {
                return null;
            }

            modifiers |= modifier;
        }

        return IsSafe(modifiers) && Keys.TryGetValue(parts[^1], out var key) ? new Shortcut(modifiers, key) : null;
    }

    /// <summary>A shortcut from the keys that are held, or null when it can't work everywhere.</summary>
    public static Shortcut? From(ShortcutModifiers modifiers, int key) =>
        IsSafe(modifiers) && Keys.ContainsValue(key) ? new Shortcut(modifiers, key) : null;

    public override string ToString()
    {
        ShortcutModifiers[] order =
            [ShortcutModifiers.Win, ShortcutModifiers.Ctrl, ShortcutModifiers.Alt, ShortcutModifiers.Shift];
        var names = order.Where(modifier => Modifiers.HasFlag(modifier)).Select(modifier => modifier.ToString());

        return string.Join('+', names.Append(Keys.First(key => key.Value == Key).Key));
    }

    /// <summary>Without one of these, a shortcut would swallow a key that people type with.</summary>
    private static bool IsSafe(ShortcutModifiers modifiers) =>
        (modifiers & (ShortcutModifiers.Ctrl | ShortcutModifiers.Alt | ShortcutModifiers.Win)) != 0;

    private static Dictionary<string, int> AllKeys()
    {
        var keys = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Space"] = 0x20,
            ["Enter"] = 0x0D,
            ["Insert"] = 0x2D,
            ["Home"] = 0x24,
            ["End"] = 0x23,
        };

        for (var letter = 'A'; letter <= 'Z'; letter++)
        {
            keys[letter.ToString()] = letter;
        }

        for (var digit = '0'; digit <= '9'; digit++)
        {
            keys[digit.ToString()] = digit;
        }

        for (var number = 1; number <= 12; number++)
        {
            keys[$"F{number}"] = 0x6F + number;
        }

        return keys;
    }
}
