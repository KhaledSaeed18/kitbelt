using System.Text;
using Kitbelt.Core;
using Kitbelt.Tools;

namespace Kitbelt.Cli.Tests;

/// <summary>What a command left behind.</summary>
internal sealed record Ran(int Code, string Output, string Notes)
{
    public static Ran With(params string[] typed) => Command(typed);

    /// <param name="pipe">Null when nothing is piped in.</param>
    public static Ran Piped(string pipe, params string[] typed) => Command(typed, Encoding.UTF8.GetBytes(pipe));

    public static Ran Command(
        string[] typed, byte[]? pipe = null, bool showsNotes = false, IReadOnlyList<Tool>? tools = null, int? width = null,
        IReadOnlyDictionary<string, string>? problems = null)
    {
        var output = new StringWriter();
        var notes = new StringWriter();
        var terminal = new Terminal(pipe is null ? null : new MemoryStream(pipe), output, notes)
        {
            ShowsNotes = showsNotes,
            Width = width,
        };
        var code = new KitbeltCommand(tools ?? ToolList.All, terminal) { Problems = problems ?? new Dictionary<string, string>() }.Run(typed);

        return new Ran(code, output.ToString(), notes.ToString());
    }
}
