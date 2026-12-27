using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.Requests;

namespace Kitbelt.Tools.Code;

/// <summary>Turns a "docker run" command into a file for Docker Compose.</summary>
public static partial class ComposeTool
{
    public static TextTool Tool { get; } = new()
    {
        Id = "docker-compose",
        Command = "compose",
        Name = "Docker run to Compose",
        Description = "A compose.yaml from a docker run command",
        Group = ToolGroups.Text,
        Section = "Make code",
        Icon = "\uE7B8",
        OtherWords = ["docker compose", "compose file", "docker run", "container command"],
        InputHint = "Paste a docker run command, such as docker run -d -p 8080:80 nginx",
        KeepLines = true,
        Fits = text => Command().IsMatch(text),
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            return TextResult.Empty;
        }

        try
        {
            var run = DockerRun.Read(input.Text);
            return new(run.Write()) { Note = run.LeftOut.Count == 0 ? null : $"{string.Join(", ", run.LeftOut)} left out" };
        }
        catch (RequestMistake mistake)
        {
            return new("") { Problem = new(mistake.Message, mistake.Position) };
        }
    }

    [GeneratedRegex(@"\A\s*(sudo\s+)?(docker|podman)\s+(container\s+)?run\s")]
    private static partial Regex Command();
}
