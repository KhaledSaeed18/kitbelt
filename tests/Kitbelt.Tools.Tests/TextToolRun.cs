using Kitbelt.Core;

namespace Kitbelt.Tools.Tests;

/// <summary>Runs a text tool the way its page does.</summary>
internal static class TextToolRun
{
    /// <param name="chosen">What isn't the default, as the id of the option and the start of the choice.</param>
    public static TextResult With(this TextTool tool, string text, params (string Id, string Choice)[] chosen) => tool.With(text, "", chosen);

    public static TextResult With(this TextTool tool, string text, string field, params (string Id, string Choice)[] chosen) =>
        tool.Run(new(text, field, tool.Options.ToDictionary(
            option => option.Id,
            option => chosen.Where(one => one.Id == option.Id).Select(one => option.Choices.First(choice => choice.StartsWith(one.Choice, StringComparison.Ordinal)))
                .FirstOrDefault(option.Choices[0]))));
}
