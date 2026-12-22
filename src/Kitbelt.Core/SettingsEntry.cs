namespace Kitbelt.Core;

/// <summary>Lets search find the settings page like a tool. It is in no list of tools.</summary>
public static class SettingsEntry
{
    public static readonly Tool Tool = new()
    {
        Id = "settings",
        Name = "Settings",
        Description = "Change the look, the shortcut for search and which tools are shown, or make a tool",
        Group = new("kitbelt", "Kitbelt", "\uE713"),
        Icon = "\uE713",
        OtherWords =
        [
            "options", "preferences", "theme", "dark mode", "light mode", "appearance", "font", "hotkey",
            "new tool", "add tool", "own tools", "custom tool", "my scripts", "scripts",
        ],
    };
}
