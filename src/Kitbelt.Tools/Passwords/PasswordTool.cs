using System.Globalization;
using System.Security.Cryptography;
using Kitbelt.Core;

namespace Kitbelt.Tools.Passwords;

/// <summary>Makes random passwords and secrets, with the random numbers that Windows also uses for keys.</summary>
public static class PasswordTool
{
    private const int Most = 1_000;

    private const string Small = "abcdefghijklmnopqrstuvwxyz";
    private const string Capital = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string Digits = "0123456789";

    // Without quotes, backslashes, spaces and $, which mean something in a terminal or a config file.
    private const string Signs = "!#%*+-.:=?@^_~";

    private const string Kind = "kind";
    private const string Length = "length";

    private static readonly (string Name, string[] Sets)[] Kinds =
    [
        ("Letters, digits and signs", [Small, Capital, Digits, Signs]),
        ("Letters and digits", [Small, Capital, Digits]),
        // Without l and 1, O and 0, and everything else that is mixed up when somebody reads it out.
        ("Easy to read out", ["abcdefghijkmnpqrstuvwxyz", "23456789"]),
        ("Hex, for keys", ["0123456789abcdef"]),
        ("Only digits, for a PIN", [Digits]),
    ];

    public static TextTool Tool { get; } = new()
    {
        Id = "passwords",
        Command = "password",
        Name = "Passwords and tokens",
        Description = "Create random passwords and secrets",
        Group = ToolGroups.Text,
        Section = "Generate",
        Icon = "\uE72E",
        OtherWords = ["secret", "random string", "api key", "generate password", "pin"],
        InputHint = "Type how many to make",
        Options =
        [
            new(Kind, "Made of", [.. Kinds.Select(kind => kind.Name)]),
            new(Length, "Length", "20", "4", "6", "8", "12", "16", "32", "64", "128"),
        ],
        KeepLines = true,
        IsSecret = true,
        Again = "New",
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        var text = input.Text.Trim();
        var count = 1;

        if (text.Length > 0 && (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count) || count is < 1 or > Most))
        {
            return new("") { Problem = new(string.Create(CultureInfo.InvariantCulture, $"Type a number from 1 to {Most:N0}."), input.Text.IndexOf(text[0])) };
        }

        var sets = Kinds.First(kind => kind.Name == input.Options[Kind]).Sets;
        var length = int.Parse(input.Options[Length], CultureInfo.InvariantCulture);
        var bits = length * Math.Log2(sets.Sum(set => set.Length));

        return new(string.Join('\n', Enumerable.Range(0, count).Select(_ => Make(sets, length))))
        {
            Note = bits switch { < 45 => "Weak", < 75 => "Fair", _ => "Strong" } + string.Create(CultureInfo.InvariantCulture, $", {bits:0} bits"),
        };
    }

    /// <summary>
    /// Many pages want a letter of each kind. Making a new one until it has them keeps every password that fits as
    /// likely as any other.
    /// </summary>
    private static string Make(string[] sets, int length)
    {
        var all = string.Concat(sets);

        while (true)
        {
            var password = RandomNumberGenerator.GetString(all, length);

            if (length < sets.Length || sets.All(set => password.AsSpan().ContainsAny(set)))
            {
                return password;
            }
        }
    }
}
