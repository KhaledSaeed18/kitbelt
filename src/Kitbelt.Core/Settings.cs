using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kitbelt.Core;

// The values have setters, because the JSON reader forgets the defaults of init-only ones.

/// <summary>What the user chose. It is all in one file that can be read, edited and copied.</summary>
public sealed record Settings
{
    /// <summary>Opens search from anywhere in Windows. Empty for none.</summary>
    public string Shortcut { get; set; } = "Ctrl+Alt+K";

    /// <summary>Whether search also finds apps, projects, links and files, or only tools.</summary>
    public bool FindEverything { get; set; } = true;

    /// <summary>Whether Kitbelt starts when the user signs in, so the shortcut always works.</summary>
    public bool StartWithWindows { get; set; }

    /// <summary>The ids of the pinned tools, in the order of the home page.</summary>
    public IReadOnlyList<string> Pinned { get; set; } = [];

    /// <summary>The ids of the tools that aren't shown.</summary>
    public IReadOnlyList<string> Hidden { get; set; } = [];

    /// <summary>What the user calls a tool, by tool id.</summary>
    public Dictionary<string, string> Names { get; set; } = [];

    /// <summary>The id of the group the user moved a tool to, by tool id.</summary>
    public Dictionary<string, string> Groups { get; set; } = [];

    /// <summary>What opens a tool from anywhere in Windows, by tool id.</summary>
    public Dictionary<string, string> Shortcuts { get; set; } = [];

    /// <summary>Colors, fonts, corners and spacing.</summary>
    public LookSettings Look { get; set; } = new();

    /// <summary>The options of each tool that aren't at their default, by tool id and option id.</summary>
    public Dictionary<string, Dictionary<string, string>> Tools { get; set; } = [];

    /// <summary>Entries of a newer or older Kitbelt. They are kept when the file is saved.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Others { get; set; }
}

/// <summary>What Kitbelt remembers by itself, apart from the settings.</summary>
public sealed record Memory
{
    /// <summary>The ids of the tools used last, newest first.</summary>
    public IReadOnlyList<string> Recent { get; set; } = [];

    /// <summary>Whether the user was told that a closed Kitbelt keeps running.</summary>
    public bool ToldItKeepsRunning { get; set; }

    /// <summary>Where the window was last. Null before it was closed for the first time.</summary>
    public WindowSpot? Window { get; set; }

    /// <summary>What background tools keep, by tool id.</summary>
    public Dictionary<string, string> Kept { get; set; } = [];

    /// <summary>The ids of the background tools that are on again after a start.</summary>
    public IReadOnlyList<string> On { get; set; } = [];
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    RespectNullableAnnotations = true,
    WriteIndented = true)]
[JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(Memory))]
public sealed partial class SettingsJson : JsonSerializerContext
{
    private static SettingsJson? _readable;

    /// <summary>Writes "Ctrl+Alt+K" as it is. The default turns each plus into a code.</summary>
    public static SettingsJson Readable => _readable ??=
        new(new JsonSerializerOptions(Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
