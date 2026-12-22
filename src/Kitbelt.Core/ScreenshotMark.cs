namespace Kitbelt.Core;

/// <summary>Something that was drawn on a screenshot. All places are pixels of the picture.</summary>
public abstract record ScreenshotMark;

/// <summary>Points from the first place to the second.</summary>
public sealed record ArrowMark(int FromX, int FromY, int ToX, int ToY) : ScreenshotMark;

/// <summary>A number in a circle. They count up in the order in which they were added.</summary>
public sealed record NumberMark(int X, int Y) : ScreenshotMark;

/// <summary>Covers an area, so that nobody can find out what was there.</summary>
public sealed record HideMark(ScreenArea Area) : ScreenshotMark;
