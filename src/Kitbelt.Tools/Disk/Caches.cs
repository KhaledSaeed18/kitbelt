namespace Kitbelt.Tools.Disk;

/// <summary>Knows where package managers and build tools keep what they have downloaded.</summary>
internal static class Caches
{
    public static IReadOnlyList<DiskPlace> All() => All(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetEnvironmentVariable);

    /// <param name="setting">Reads a variable with which the user moved a cache.</param>
    internal static IReadOnlyList<DiskPlace> All(string home, string local, Func<string, string?> setting)
    {
        return
        [
            .. new[]
            {
                Cache("npm", In("npm_config_cache") ?? Path.Combine(local, "npm-cache")),
                Cache("Yarn", In("YARN_CACHE_FOLDER") ?? Path.Combine(local, @"Yarn\Cache")),
                Cache("pip", In("PIP_CACHE_DIR") ?? Path.Combine(local, @"pip\cache")),
                Cache("uv", In("UV_CACHE_DIR") ?? Path.Combine(local, @"uv\cache")),
                Cache("NuGet", In("NUGET_PACKAGES") ?? Path.Combine(home, @".nuget\packages")),
                Cache("NuGet downloads", Path.Combine(local, @"NuGet\v3-cache")),
                Cache("Gradle", Path.Combine(In("GRADLE_USER_HOME") ?? Path.Combine(home, ".gradle"), "caches")),
                Cache("Cargo", Path.Combine(In("CARGO_HOME") ?? Path.Combine(home, ".cargo"), @"registry\cache")),
                Cache("Go modules", In("GOMODCACHE") ?? Path.Combine(In("GOPATH") ?? Path.Combine(home, "go"), @"pkg\mod")),
                new DiskPlace("Go builds", In("GOCACHE") ?? Path.Combine(local, "go-build"), "The next builds take longer."),
                Cache("Dart and Flutter", In("PUB_CACHE") ?? Path.Combine(local, @"Pub\Cache")),
                new DiskPlace(
                    "Browsers of Playwright",
                    In("PLAYWRIGHT_BROWSERS_PATH") ?? Path.Combine(local, "ms-playwright"),
                    "\"npx playwright install\" gets them again."),
                Cache("Electron", Path.Combine(local, @"electron\Cache")),
            }
            .Where(place => Directory.Exists(place.Folder)),
        ];

        // A relative path would depend on where a tool runs.
        string? In(string name) => setting(name) is { } folder && Path.IsPathFullyQualified(folder) ? folder : null;
    }

    private static DiskPlace Cache(string name, string folder) => new(name, folder, "What is needed is downloaded again.");
}
