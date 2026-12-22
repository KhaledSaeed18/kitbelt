using System.Text.RegularExpressions;

namespace Kitbelt.Core;

/// <summary>People type a port alone, but also as in an address.</summary>
public static partial class TypedPort
{
    /// <summary>Makes 3000 out of :3000, *:3000, localhost:3000 and http://localhost:3000/login. Other words stay as they are.</summary>
    public static string Short(string word) =>
        InAddress().Match(word) is { Success: true } address ? address.Groups["port"].Value : word;

    [GeneratedRegex(@"^([a-z]+://)?(localhost|\*|[0-9.]+|\[[0-9a-f:]*\])?:(?<port>[0-9]{1,5})([/?#].*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex InAddress();
}
