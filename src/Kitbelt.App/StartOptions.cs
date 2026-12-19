namespace Kitbelt;

/// <summary>Options for trying the app, given when it is started.</summary>
/// <param name="ToolsFile">--tools: a JSON file with the tools to show instead of the built-in ones.</param>
internal sealed record StartOptions(string? ToolsFile)
{
    public static StartOptions From(string[] arguments) => new(ValueOf("--tools", arguments));

    private static string? ValueOf(string option, string[] arguments)
    {
        var index = Array.IndexOf(arguments, option);
        return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
    }
}
