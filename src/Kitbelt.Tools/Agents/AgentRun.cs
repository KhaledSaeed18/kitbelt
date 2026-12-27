namespace Kitbelt.Tools.Agents;

/// <summary>A command that an agent ran. It can hold secrets, so it is never written to a file.</summary>
/// <param name="Id">The same in every copy of the log.</param>
/// <param name="Ended">When the agent got the answer, or null while it waits. The times are in UTC.</param>
internal sealed record AgentCommand(string Id, string Text, DateTime Started, DateTime? Ended, bool Failed);

/// <summary>What a session of an agent ran.</summary>
internal sealed record AgentRun(string Id, string Agent, string Title, string? Folder, IReadOnlyList<AgentCommand> Commands);
