using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kitbelt.Core;

/// <summary>How Kitbelt looks, as it is in the settings file. Everything that is empty is automatic.</summary>
public sealed record LookSettings
{
    /// <summary>"light" or "dark". Empty for the same as Windows.</summary>
    public string Mode { get; set; } = "";

    /// <summary>"terracotta". Empty for the colors of Windows.</summary>
    public string Colors { get; set; } = "";

    /// <summary>A color such as "#d9634a" for buttons and switches. Empty for the one that fits the colors.</summary>
    public string Accent { get; set; } = "";

    /// <summary>The name of an installed font. Empty for the one of Windows.</summary>
    public string Font { get; set; } = "";

    /// <summary>The font of inputs and results.</summary>
    public string CodeFont { get; set; } = "";

    /// <summary>"round" or "square". Empty for what fits the colors.</summary>
    public string Corners { get; set; } = "";

    /// <summary>"compact". Empty for the spacing of Windows.</summary>
    public string Spacing { get; set; } = "";

    /// <inheritdoc cref="Settings.Others"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Others { get; set; }
}
