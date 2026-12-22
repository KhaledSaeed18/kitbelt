using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Agents;

/// <summary>OpenCode keeps the tokens of each answer in its database.</summary>
internal sealed class OpenCodeUsage
{
    private (DateTime Written, DateTime Since) _read;
    private IReadOnlyList<AgentAnswer> _answers = [];

    public IReadOnlyList<AgentAnswer> Read(string folder, DateTime since)
    {
        var database = Path.Combine(folder, "opencode.db");

        if (!File.Exists(database))
        {
            return [];
        }

        // What is new stands in a second file first.
        var state = (new[] { database, database + "-wal" }.Max(File.GetLastWriteTimeUtc), since);

        if (state != _read)
        {
            try
            {
                (_answers, _read) = ([.. WindowsDatabase.Read(database, Question(since)).Select(ToAnswer).OfType<AgentAnswer>()], state);
            }
            catch (IOException)
            {
                // It is busy, or from a version that keeps its answers in another way.
            }
        }

        return _answers;
    }

    private static string Question(DateTime since) => string.Create(CultureInfo.InvariantCulture, $"""
        select m.id, m.time_created, s.directory,
            json_extract(m.data, '$.tokens.input'), json_extract(m.data, '$.tokens.cache.write'),
            json_extract(m.data, '$.tokens.output'), json_extract(m.data, '$.tokens.reasoning'),
            json_extract(m.data, '$.tokens.cache.read')
        from session_message m join session_v2 s on s.id = m.session_id
        where m.type = 'assistant' and m.time_created >= {new DateTimeOffset(since).ToUnixTimeMilliseconds()} and json_valid(m.data)
        """);

    private static AgentAnswer? ToAnswer(string?[] row) =>
        AgentFiles.FromMilliseconds(Number(row[1])) is { } time
            ? new AgentAnswer(
                $"opencode {row[0]}",
                "OpenCode",
                AgentFiles.Folder(row[2]),
                time,
                new TokenUse(Number(row[3]) + Number(row[4]), Number(row[5]) + Number(row[6]), Number(row[7])))
            : null;

    private static long Number(string? text) =>
        long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : 0;
}
