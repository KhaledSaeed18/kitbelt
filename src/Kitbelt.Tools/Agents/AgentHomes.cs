namespace Kitbelt.Tools.Agents;

/// <summary>Where the agents keep what counts for all projects.</summary>
/// <param name="User">The user's own folder. Some files are there, whatever an agent is told to use instead.</param>
/// <param name="ClaudeState">The file with the projects and servers of Claude Code.</param>
internal sealed record AgentHomes(string User, string Claude, string ClaudeState, string Codex, string OpenCode)
{
    /// <summary>The usual folders, or those that the agents are told to use instead.</summary>
    public static AgentHomes Find() =>
        Find(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetEnvironmentVariable);

    internal static AgentHomes Find(string user, Func<string, string?> variable)
    {
        var claude = Chosen("CLAUDE_CONFIG_DIR");

        return new(
            user,
            claude ?? Path.Combine(user, ".claude"),
            Path.Combine(claude ?? user, ".claude.json"),
            Chosen("CODEX_HOME") ?? Path.Combine(user, ".codex"),
            Path.Combine(Chosen("XDG_CONFIG_HOME") ?? Path.Combine(user, ".config"), "opencode"));

        string? Chosen(string name) => AgentFiles.Folder(variable(name));
    }
}
