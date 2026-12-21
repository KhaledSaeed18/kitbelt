namespace Kitbelt.Core;

/// <summary>A brush of WinUI and its color in both modes, as #aarrggbb or #rrggbb.</summary>
public sealed record BrushColor(string Brush, string Dark, string Light);
