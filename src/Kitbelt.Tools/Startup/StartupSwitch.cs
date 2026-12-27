using System.Security;
using Kitbelt.Tools.Admin;
using Microsoft.Win32;

namespace Kitbelt.Tools.Startup;

/// <summary>Whether Windows really starts something. Task Manager uses the same switches.</summary>
internal static class StartupSwitch
{
    public const string Change = "startup";

    private const string Path = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    private static readonly string[] Kinds = ["Run", "Run32", "StartupFolder"];

    /// <summary>An odd first byte means off. Without a switch, it is on.</summary>
    public static bool IsOn(RegistryKey root, string kind, string name)
    {
        using var key = root.OpenSubKey(Path + kind);
        return !(key?.GetValue(name) is byte[] and [var state, ..] && state % 2 == 1);
    }

    /// <returns>Why it didn't work, or null.</returns>
    public static string? Set(bool isForAll, string kind, string name, bool isOn)
    {
        if (isForAll)
        {
            return AdminChange.Ask(Change, [kind, name, isOn ? "on" : "off"]);
        }

        try
        {
            Write(Registry.CurrentUser, kind, name, isOn);
            return null;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or SecurityException)
        {
            return $"It can't be changed. {problem.Message}";
        }
    }

    /// <summary>For the Kitbelt that runs as administrator.</summary>
    public static bool ChangeForAll(IReadOnlyList<string> words)
    {
        if (words is not [var kind, { Length: > 0 } name, ("on" or "off") and var state] || !Kinds.Contains(kind))
        {
            throw new ArgumentException("A kind, a name, and on or off are needed.", nameof(words));
        }

        Write(Registry.LocalMachine, kind, name, state == "on");
        return true;
    }

    internal static void Write(RegistryKey root, string kind, string name, bool isOn)
    {
        using var key = root.CreateSubKey(Path + kind);

        // The first byte is the switch. The last eight say since when it is off, for Task Manager.
        var value = new byte[12];
        value[0] = (byte)(isOn ? 2 : 3);

        if (!isOn)
        {
            BitConverter.TryWriteBytes(value.AsSpan(4), DateTime.UtcNow.ToFileTimeUtc());
        }

        key.SetValue(name, value, RegistryValueKind.Binary);
    }
}
