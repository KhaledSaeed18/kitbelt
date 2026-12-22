using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Measure;

/// <summary>What the tools count sizes in.</summary>
internal static class ScreenUnit
{
    private const string Id = "unit";
    private const string Unscaled = "Pixels at 100% scaling, as in CSS";

    public static ToolOption Option { get; } = new(Id, "Count in", ["Pixels of the screen", Unscaled]);

    /// <summary>What to divide the pixels of the screen by.</summary>
    public static double Of(ScreenSpot spot, IReadOnlyDictionary<string, string> options) =>
        options[Id] == Unscaled ? spot.Scale : 1;

    public static string Write(double pixels) => Math.Round(pixels, 2).ToString(CultureInfo.InvariantCulture);
}
