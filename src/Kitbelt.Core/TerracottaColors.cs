namespace Kitbelt.Core;

/// <summary>Near-black or bone paper with terracotta ink, as on https://khaledsaeed.tech.</summary>
public static class TerracottaColors
{
    private static readonly BrushColor Paper = new("", "#1a1715", "#f5f1ea");
    private static readonly BrushColor Card = new("", "#23201d", "#ece7df");
    private static readonly BrushColor Fill = new("", "#2f2a28", "#ece7df");
    private static readonly BrushColor Hover = new("", "#332e2b", "#e3ddd3");
    private static readonly BrushColor Text = new("", "#ebe7e1", "#1a1715");
    private static readonly BrushColor SoftText = new("", "#a6a09a", "#6b645e");
    private static readonly BrushColor Faint = new("", "#58514c", "#b4aca3");
    private static readonly BrushColor Line = new("", "#1fdbcbb9", "#241a1715");
    private static readonly BrushColor StrongLine = new("", "#3ddbcbb9", "#471a1715");
    private static readonly BrushColor Focus = new("", "#d9634a", "#d9634a");

    public static IReadOnlyList<BrushColor> All { get; } =
    [
        .. Use(Paper,
            "WindowBackgroundBrush",
            "LayerFillColorDefaultBrush",
            "SolidBackgroundFillColorBaseBrush",
            "SolidBackgroundFillColorBaseAltBrush",
            "SolidBackgroundFillColorSecondaryBrush",
            "ControlFillColorInputActiveBrush",
            "FocusStrokeColorInnerBrush"),
        .. Use(Card,
            "CardBackgroundFillColorDefaultBrush",
            "SolidBackgroundFillColorTertiaryBrush",
            "SolidBackgroundFillColorQuarternaryBrush",
            "LayerFillColorAltBrush",
            "ControlAltFillColorSecondaryBrush",
            "ControlFillColorTertiaryBrush",
            "SubtleFillColorTertiaryBrush",
            "AcrylicBackgroundFillColorDefaultBrush",
            "AcrylicInAppFillColorDefaultBrush",
            "DesktopAcrylicTransparentBrush"),
        .. Use(Fill,
            "CardBackgroundFillColorSecondaryBrush",
            "ControlFillColorDefaultBrush",
            "ControlFillColorDisabledBrush",
            "ControlAltFillColorTertiaryBrush"),
        .. Use(Hover,
            "ControlFillColorSecondaryBrush",
            "ControlAltFillColorQuarternaryBrush",
            "SubtleFillColorSecondaryBrush"),
        .. Use(Text, "TextFillColorPrimaryBrush"),
        .. Use(SoftText,
            "TextFillColorSecondaryBrush",
            "TextFillColorTertiaryBrush",
            "ControlStrongFillColorDefaultBrush",
            "ControlStrongStrokeColorDefaultBrush"),
        .. Use(Faint,
            "TextFillColorDisabledBrush",
            "ControlStrongFillColorDisabledBrush",
            "ControlStrongStrokeColorDisabledBrush"),
        .. Use(Line,
            "CardStrokeColorDefaultBrush",
            "ControlStrokeColorDefaultBrush",
            "DividerStrokeColorDefaultBrush"),
        .. Use(StrongLine,
            "ControlStrokeColorSecondaryBrush",
            "SurfaceStrokeColorDefaultBrush",
            "SurfaceStrokeColorFlyoutBrush"),
        .. Use(Focus, "FocusStrokeColorOuterBrush"),
    ];

    private static IEnumerable<BrushColor> Use(BrushColor color, params string[] brushes) =>
        brushes.Select(brush => color with { Brush = brush });
}
