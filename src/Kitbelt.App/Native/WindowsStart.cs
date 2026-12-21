using System.Security;
using Microsoft.Win32;

namespace Kitbelt.Native;

/// <summary>Kitbelt's entry in the list of apps that Windows starts when the user signs in.</summary>
/// <param name="name">What the entry is called. Each settings folder has its own.</param>
internal sealed class WindowsStart(string name, StartOptions options)
{
    private const string Apps = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // Task Manager and the Settings app of Windows turn an entry off here, and leave it in the list.
    private const string Switches = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    private string Command
    {
        get
        {
            var command = $"\"{Environment.ProcessPath}\" {StartOptions.Hidden}";
            return options.HasUsualSettings ? command : $"{command} --settings \"{options.SettingsFolder}\"";
        }
    }

    /// <summary>Why the last change didn't work.</summary>
    public string? Problem { get; private set; }

    /// <summary>Whether Windows really starts it, which can also be turned off in Task Manager.</summary>
    public bool IsOn => Try(() =>
    {
        using var apps = Registry.CurrentUser.OpenSubKey(Apps);
        return apps?.GetValue(name) is string && !IsSwitchedOff();
    });

    /// <summary>Brings the entry in line with the settings. It also follows Kitbelt to another folder.</summary>
    /// <param name="isAsked">Whether the user just turned it on here, which also undoes Task Manager's switch.</param>
    public void Use(bool isWanted, bool isAsked = false)
    {
        Problem = null;
        Try(() =>
        {
            using var apps = Registry.CurrentUser.CreateSubKey(Apps);

            if (!isWanted)
            {
                apps.DeleteValue(name, throwOnMissingValue: false);
            }
            else if (apps.GetValue(name) as string != Command)
            {
                apps.SetValue(name, Command);
            }

            if (isAsked || !isWanted)
            {
                using var switches = Registry.CurrentUser.OpenSubKey(Switches, writable: true);
                switches?.DeleteValue(name, throwOnMissingValue: false);
            }

            return true;
        });
    }

    private bool IsSwitchedOff()
    {
        using var switches = Registry.CurrentUser.OpenSubKey(Switches);

        // An odd first byte means off.
        return switches?.GetValue(name) is byte[] and [var state, ..] && state % 2 == 1;
    }

    private bool Try(Func<bool> work)
    {
        try
        {
            return work();
        }
        catch (Exception problem) when (problem is IOException or SecurityException or UnauthorizedAccessException)
        {
            Problem = problem.Message;
            return false;
        }
    }
}
