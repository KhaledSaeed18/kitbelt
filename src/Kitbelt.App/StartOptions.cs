using Microsoft.UI.Xaml;

namespace Kitbelt;

/// <summary>Options for trying the app, given when it is started.</summary>
/// <param name="ToolsFile">--tools: a JSON file with the tools to show instead of the built-in ones.</param>
/// <param name="Theme">--theme: light or dark, whatever Windows uses.</param>
/// <param name="SettingsFolder">--settings: another folder for the settings, to leave the real ones alone.</param>
public sealed record StartOptions(string? ToolsFile, ApplicationTheme? Theme, string SettingsFolder)
{
    public static StartOptions From(string[] arguments) => new(
        ValueOf("--tools", arguments),
        Enum.TryParse<ApplicationTheme>(ValueOf("--theme", arguments), ignoreCase: true, out var theme) ? theme : null,
        Path.GetFullPath(ValueOf("--settings", arguments) ?? DefaultSettingsFolder));

    private static string DefaultSettingsFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Kitbelt");

    private static string? ValueOf(string option, string[] arguments)
    {
        var index = Array.IndexOf(arguments, option);
        return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
    }
}
