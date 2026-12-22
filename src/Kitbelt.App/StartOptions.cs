using Microsoft.UI.Xaml;

namespace Kitbelt;

/// <summary>Options that are given when the app is started, mostly for trying it.</summary>
/// <param name="ToolsFile">--tools: a JSON file with the tools to show instead of the built-in ones.</param>
/// <param name="Theme">--theme: light or dark, whatever Windows uses.</param>
/// <param name="SettingsFolder">--settings: another folder for the settings, to leave the real ones alone.</param>
/// <param name="IsHidden">--hidden: only the icon next to the clock, as when Windows starts it.</param>
public sealed record StartOptions(string? ToolsFile, ApplicationTheme? Theme, string SettingsFolder, bool IsHidden)
{
    public const string Hidden = "--hidden";

    /// <summary>Whether it is the folder that a start without options uses.</summary>
    public bool HasUsualSettings =>
        SettingsFolder.Equals(DefaultSettingsFolder, StringComparison.OrdinalIgnoreCase);

    public static StartOptions From(string[] arguments) => new(
        ValueOf("--tools", arguments),
        Enum.TryParse<ApplicationTheme>(ValueOf("--theme", arguments), ignoreCase: true, out var theme) ? theme : null,
        Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(ValueOf("--settings", arguments) is { } folder && !string.IsNullOrWhiteSpace(folder) ? folder : DefaultSettingsFolder)),
        arguments.Contains(Hidden));

    private static string DefaultSettingsFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Kitbelt");

    private static string? ValueOf(string option, string[] arguments)
    {
        var index = Array.IndexOf(arguments, option);
        return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
    }
}
