using System.Runtime.InteropServices;
using System.Security;
using Kitbelt.Tools.Admin;
using Microsoft.Win32;

namespace Kitbelt.Tools.Variables;

/// <param name="Value">As it is written, so %USERPROFILE% stays that.</param>
internal sealed record Variable(string Name, string Value);

/// <summary>The variables of the user, or those of the PC, where Windows keeps them.</summary>
internal sealed class VariableStore(RegistryKey root, string path, bool needsAdmin)
{
    public const string Change = "variable";

    public static VariableStore OfUser { get; } = new(Registry.CurrentUser, "Environment", needsAdmin: false);

    public static VariableStore OfPc { get; } =
        new(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment", needsAdmin: true);

    public IReadOnlyList<Variable> Read()
    {
        using var key = root.OpenSubKey(path);

        return key is null ? [] :
        [
            .. key.GetValueNames()
                .Where(name => name.Length > 0)
                .Select(name => new Variable(name, ValueIn(key, name) ?? ""))
                .OrderBy(variable => variable.Name, StringComparer.CurrentCultureIgnoreCase),
        ];
    }

    /// <param name="before">What the user saw, or null for a new one.</param>
    /// <param name="after">Null deletes it.</param>
    /// <returns>Why it didn't work, or null.</returns>
    public string? Set(string name, string? before, string? after)
    {
        if (needsAdmin)
        {
            return AdminChange.Ask(Change, [name, Word(before), Word(after)]);
        }

        try
        {
            return Write(name, before, after) ? null : AdminChange.OutdatedMessage;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or SecurityException or ArgumentException)
        {
            return $"It can't be changed. {problem.Message}";
        }
    }

    /// <summary>For the Kitbelt that runs as administrator.</summary>
    public static bool ChangeForAll(IReadOnlyList<string> words) =>
        words is [var name, var before, var after]
            ? OfPc.Write(name, Value(before), Value(after))
            : throw new ArgumentException("Three words are needed.", nameof(words));

    // A missing value isn't the same as an empty one.
    private static string Word(string? value) => value is null ? "-" : "=" + value;

    private static string? Value(string word) => word.StartsWith('=') ? word[1..] : null;

    /// <returns>False when it isn't what the user saw any more.</returns>
    internal bool Write(string name, string? before, string? after)
    {
        using var key = root.OpenSubKey(path, writable: true) ?? throw new IOException("Windows keeps no variables there.");

        if (ValueIn(key, name) != before)
        {
            return false;
        }

        if (after is null)
        {
            key.DeleteValue(name, throwOnMissingValue: false);
        }
        else
        {
            // Only this kind has its %names% filled in. One that has it already keeps it.
            var isFilledIn = after.Contains('%') || (before is not null && key.GetValueKind(name) == RegistryValueKind.ExpandString);
            key.SetValue(name, after, isFilledIn ? RegistryValueKind.ExpandString : RegistryValueKind.String);
        }

        Tell();
        return true;
    }

    private static string? ValueIn(RegistryKey key, string name) =>
        key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString();

    /// <summary>Lets Explorer know, so that programs it starts from now on get the change.</summary>
    private static void Tell()
    {
        const nint allWindows = 0xFFFF;
        const uint settingChanged = 0x1A;
        const uint notIfHung = 2;
        SendMessageTimeoutW(allWindows, settingChanged, 0, "Environment", notIfHung, 1000, out _);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SendMessageTimeoutW(nint window, uint message, nint first, string second, uint how, uint wait, out nint result);
}
