namespace Kitbelt.Core;

/// <summary>One thing to choose for the look.</summary>
/// <param name="Value">How it is written in the settings file. Empty for the automatic one.</param>
public sealed record LookChoice(string Value, string Name);

/// <summary>What the look settings mean, and what is wrong with them.</summary>
/// <param name="IsDark">Null for the same as Windows.</param>
/// <param name="Accent">Null for the accent color of Windows.</param>
/// <param name="Font">Null for the font of Windows.</param>
/// <param name="CodeFont">Null for the usual one.</param>
/// <param name="Problems">One sentence for each setting that can't be used.</param>
public sealed record Look(
    bool? IsDark,
    bool IsTerracotta,
    Rgb? Accent,
    string? Font,
    string? CodeFont,
    bool IsSquare,
    bool IsCompact,
    IReadOnlyList<string> Problems)
{
    private const string Terracotta = "terracotta";

    private static readonly Rgb TerracottaAccent = new(0xD9, 0x63, 0x4A);

    public static IReadOnlyList<LookChoice> Modes { get; } =
        [new("", "Same as Windows"), new("light", "Light"), new("dark", "Dark")];

    public static IReadOnlyList<LookChoice> Colors { get; } =
        [new("", "Windows"), new(Terracotta, "Terracotta")];

    /// <summary>Any other color works too.</summary>
    public static IReadOnlyList<LookChoice> Accents { get; } =
    [
        new("", "Automatic"),
        new("#0078d4", "Blue"),
        new("#038387", "Teal"),
        new("#107c10", "Green"),
        new("#f7630c", "Orange"),
        new("#e81123", "Red"),
        new("#e3008c", "Pink"),
        new("#8764b8", "Purple"),
    ];

    public static IReadOnlyList<LookChoice> Corners { get; } =
        [new("", "Automatic"), new("round", "Round"), new("square", "Square")];

    public static IReadOnlyList<LookChoice> Spacings { get; } =
        [new("", "Normal"), new("compact", "Compact")];

    public static Look From(LookSettings settings)
    {
        var problems = new List<string>();
        var mode = Choose(settings.Mode, "mode", Modes);
        var isTerracotta = Choose(settings.Colors, "colors", Colors) == Terracotta;
        var corners = Choose(settings.Corners, "corners", Corners);
        var isCompact = Choose(settings.Spacing, "spacing", Spacings).Length > 0;
        var accent = Rgb.FromHex(settings.Accent);

        if (accent is null && !string.IsNullOrWhiteSpace(settings.Accent))
        {
            problems.Add($"\"{settings.Accent}\" can't be the accent. Use a color like #d9634a.");
        }

        return new Look(
            mode.Length == 0 ? null : mode == "dark",
            isTerracotta,
            accent ?? (isTerracotta ? TerracottaAccent : null),
            NameOf(settings.Font),
            NameOf(settings.CodeFont),
            corners.Length == 0 ? isTerracotta : corners == "square",
            isCompact,
            problems);

        string Choose(string value, string setting, IReadOnlyList<LookChoice> choices)
        {
            if (Find(value, choices) is { } choice)
            {
                return choice.Value;
            }

            var allowed = string.Join(" or ", choices.Where(choice => choice.Value.Length > 0).Select(choice => choice.Value));
            problems.Add($"\"{value}\" can't be the {setting}. Use {allowed}, or leave it empty.");
            return "";
        }

        static string? NameOf(string font) => string.IsNullOrWhiteSpace(font) ? null : font.Trim();
    }

    /// <summary>The choice that is written like this in the settings file, if there is one.</summary>
    public static LookChoice? Find(string value, IReadOnlyList<LookChoice> choices) =>
        choices.FirstOrDefault(choice => choice.Value.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
}
