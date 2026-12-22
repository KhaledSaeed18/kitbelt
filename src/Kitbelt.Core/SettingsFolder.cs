namespace Kitbelt.Core;

/// <summary>Where Kitbelt keeps the settings, and what the user saves in it.</summary>
public static class SettingsFolder
{
    /// <summary>The folder that a start without options uses.</summary>
    public static string Usual { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Kitbelt");

    /// <summary>The folder of this Kitbelt. It is set once, before anything reads it.</summary>
    public static string Current { get; set; } = Usual;
}
