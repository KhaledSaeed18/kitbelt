using System.ComponentModel;

namespace Kitbelt.Tools.Recorder;

/// <summary>The recordings since Kitbelt started. They stay in memory, because a command can hold secrets.</summary>
internal sealed class Recordings
{
    // Nobody looks further back, and each one takes some memory.
    private const int Most = 20;

    // After the command, the window waits for a key, so that its last lines can be read. The command comes in a variable,
    // because quotes and & in it would mean something for the outer command line too.
    private const string Variable = "KITBELT_COMMAND";
    private const string Around = $"/d /v:on /s /c \"\"%ComSpec%\" /d /s /c \"!{Variable}!\" & echo( & echo Done. Kitbelt shows what this command started. & pause\"";
    private const string Bare = $"/d /v:on /s /c \"\"%ComSpec%\" /d /s /c \"!{Variable}!\"\"";

    private static readonly string CommandLine = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    // What Windows starts for every window with text.
    private static readonly string[] Windows = ["conhost", "OpenConsole"];

    private readonly Lock _lock = new();
    private readonly List<(int Id, string Command, string Folder, DateTime Started, RecordingJob Job)> _all = [];
    private int _last;

    /// <summary>Those of the app.</summary>
    public static Recordings Shared { get; } = new();

    /// <returns>Why it can't be started, or null.</returns>
    public string? Start(string command, string folder, bool isShown = true)
    {
        try
        {
            var job = new RecordingJob(CommandLine, isShown ? Around : Bare, folder, new Dictionary<string, string> { [Variable] = command }, isShown);

            lock (_lock)
            {
                _all.Insert(0, (++_last, command, folder, DateTime.UtcNow, job));

                if (_all.Count > Most)
                {
                    _all.RemoveAt(Most);
                }
            }

            return null;
        }
        catch (Win32Exception problem)
        {
            return $"It can't be started. {problem.Message}";
        }
    }

    public void Forget(int id)
    {
        lock (_lock)
        {
            _all.RemoveAll(recording => recording.Id == id);
        }
    }

    /// <summary>The newest first.</summary>
    public IReadOnlyList<Recorded> Read()
    {
        lock (_lock)
        {
            return [.. _all.Select(recording => Describe(recording.Id, recording.Command, recording.Folder, recording.Started, recording.Job.Root, recording.Job.Processes()))];
        }
    }

    /// <param name="root">The command line with the window.</param>
    internal static Recorded Describe(
        int id, string command, string folder, DateTime started, int root, IReadOnlyList<RecordedProcess> all)
    {
        // The first command line in the window runs the command. When it ends, the command is done.
        var outer = all.FirstOrDefault(process => process.Id == root);
        var inner = all.FirstOrDefault(process => process.Parent == root && IsCommandLine(process));

        return new(
            id, command, folder,
            inner?.Started ?? started,
            // Without a chance to start anything, the window was closed.
            inner is null ? outer?.Ended : inner.Ended,
            inner?.Code ?? 0,
            [
                .. all.Where(process => process != outer && process != inner
                    && !(process.Name is { } name && Windows.Contains(name, StringComparer.OrdinalIgnoreCase))),
            ]);
    }

    private static bool IsCommandLine(RecordedProcess process) => "cmd".Equals(process.Name, StringComparison.OrdinalIgnoreCase);
}
