using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Layouts;

// The values have setters, because the JSON reader forgets the defaults of init-only ones.

/// <summary>Where a window was when the user saved a layout.</summary>
internal sealed record SavedWindow
{
    public string Program { get; set; } = "";

    public string Title { get; set; } = "";

    public WindowState State { get; set; }

    /// <summary>Left, top, width and height, in percent of the screen without the taskbar.</summary>
    public double[] Place { get; set; } = [];

    /// <summary>Left, top, width and height of the screen, to find it again.</summary>
    public int[] Screen { get; set; } = [];

    [JsonIgnore]
    public bool IsComplete => Place is { Length: 4 } && Screen is { Length: 4 } && Place[2] > 0 && Place[3] > 0;

    /// <summary>
    /// Where it belongs now. When its screen isn't connected, it goes to the main one, which is the first.
    /// </summary>
    /// <param name="screens">All of a screen, and the part without the taskbar.</param>
    public ScreenArea On(IReadOnlyList<(ScreenArea All, ScreenArea Free)> screens)
    {
        var saved = new ScreenArea(Screen[0], Screen[1], Screen[2], Screen[3]);
        var known = screens.Where(screen => screen.All == saved).ToArray();

        // The same screen can be at another place of the desktop.
        var free = known.Length > 0 ? known[0].Free
            : screens.Where(screen => (screen.All.Width, screen.All.Height) == (saved.Width, saved.Height)).Append(screens[0]).First().Free;
        return new WindowPlace("", Place[0], Place[1], Place[2], Place[3]).On(free);
    }
}

/// <summary>What the user saved for their windows, in one file.</summary>
internal sealed record WindowSettings
{
    /// <summary>The places of the user, one in each line. Null for the usual ones.</summary>
    public string[]? Places { get; set; }

    public Dictionary<string, SavedWindow[]> Layouts { get; set; } = [];
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    RespectNullableAnnotations = true,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true)]
[JsonSerializable(typeof(WindowSettings), TypeInfoPropertyName = "Windows")]
internal sealed partial class WindowJson : JsonSerializerContext
{
    private static WindowJson? _readable;

    /// <summary>Writes letters such as ä as they are, because people read the file.</summary>
    public static WindowJson Readable => _readable ??=
        new(new JsonSerializerOptions(Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
