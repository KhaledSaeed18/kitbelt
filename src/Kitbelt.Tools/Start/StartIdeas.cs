using System.Text.Json;
using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Start;

/// <summary>Suggests what to start for a project that nothing was written down for. Nothing of it runs before the user saved it.</summary>
internal static class StartIdeas
{
    private const long MaxSize = 1024 * 1024;

    // The first one that is installed.
    private static readonly (string File, string Line)[] Editors =
        [("zed.exe", "zed ."), ("code.cmd", "code ."), ("cursor.cmd", "cursor ."), ("windsurf.cmd", "windsurf ."), ("codium.cmd", "codium .")];

    private static readonly (string File, string Runner)[] Runners =
        [("pnpm-lock.yaml", "pnpm"), ("yarn.lock", "yarn"), ("bun.lock", "bun"), ("bun.lockb", "bun")];

    public static IReadOnlyList<string> For(string project) => For(project, name => ProgramFile.Find(name) is not null);

    internal static IReadOnlyList<string> For(string project, Func<string, bool> isInstalled) =>
    [
        Editors.FirstOrDefault(editor => isInstalled(editor.File)).Line ?? ".",
        .. Server(project) is { } server ? [server] : Array.Empty<string>(),
    ];

    private static string? Server(string project)
    {
        if (Script(Path.Combine(project, "package.json")) is { } script)
        {
            var runner = Runners.FirstOrDefault(runner => File.Exists(Path.Combine(project, runner.File))).Runner ?? "npm";
            return $"{runner} run {script}";
        }

        return File.Exists(Path.Combine(project, "manage.py")) ? "python manage.py runserver"
            : File.Exists(Path.Combine(project, "compose.yaml")) || File.Exists(Path.Combine(project, "docker-compose.yml")) ? "docker compose up"
            : null;
    }

    /// <summary>The script that starts the server of a Node project.</summary>
    private static string? Script(string path)
    {
        try
        {
            if (new FileInfo(path) is not { Exists: true, Length: <= MaxSize })
            {
                return null;
            }

            using var file = JsonDocument.Parse(File.ReadAllBytes(path));

            return file.RootElement.ValueKind == JsonValueKind.Object
                && file.RootElement.TryGetProperty("scripts", out var scripts)
                && scripts.ValueKind == JsonValueKind.Object
                    ? ((string[])["dev", "start"]).FirstOrDefault(name => scripts.TryGetProperty(name, out _))
                    : null;
        }
        catch (Exception problem) when (problem is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
    }
}
