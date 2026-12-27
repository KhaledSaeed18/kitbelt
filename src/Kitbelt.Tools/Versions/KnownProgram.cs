namespace Kitbelt.Tools.Versions;

/// <summary>A program that developers install, and how to ask for its version.</summary>
/// <param name="Command">What people type to start it.</param>
/// <param name="Question">What it answers with its version, and with nothing else.</param>
internal sealed record KnownProgram(string Name, string Command, string Question = "--version")
{
    public static IReadOnlyList<KnownProgram> Languages { get; } =
    [
        new("Node.js", "node"),
        new("Deno", "deno"),
        new("Bun", "bun"),
        new("Python", "python"),
        new(".NET", "dotnet"),
        new("Java", "java", "-version"),
        new("Go", "go", "version"),
        new("Rust", "rustc"),
        new("Ruby", "ruby"),
        new("PHP", "php"),
        new("Dart", "dart"),
        new("GCC", "gcc"),
        new("Clang", "clang"),
        new("PowerShell", "pwsh"),
    ];

    public static IReadOnlyList<KnownProgram> Others { get; } =
    [
        new("npm", "npm"),
        new("pnpm", "pnpm"),
        new("Yarn", "yarn"),
        new("pip", "pip"),
        new("uv", "uv"),
        new("Cargo", "cargo"),
        new("Composer", "composer"),
        new("Git", "git"),
        new("GitHub CLI", "gh"),
        new("Docker", "docker"),
        new("kubectl", "kubectl", "version --client"),
        new("Terraform", "terraform"),
        new("CMake", "cmake"),
        new("FFmpeg", "ffmpeg", "-version"),
        new("adb", "adb", "version"),
    ];
}
