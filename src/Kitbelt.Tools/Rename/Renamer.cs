using Kitbelt.Core;

namespace Kitbelt.Tools.Rename;

/// <summary>Renames many files: all of them, or none.</summary>
internal static class Renamer
{
    public static RenameResult Run(IReadOnlyList<NewName> names)
    {
        var changed = names.Where(name => name.IsChanged).ToArray();
        var old = changed.Select(name => name.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var done = new Stack<(string From, string To)>();

        // A name that another of the files still has is free only later. Those take a detour, so that two files can
        // also swap their names.
        var detours = changed
            .Where(name => old.Contains(name.NewPath)
                && !string.Equals(name.Path, name.NewPath, StringComparison.OrdinalIgnoreCase))
            .Select(name => (Name: name, Between: Path.Combine(Path.GetDirectoryName(name.Path)!, $"{Guid.NewGuid():N}.kitbelt")))
            .ToArray();

        try
        {
            foreach (var (name, between) in detours)
            {
                Move(name.Path, between);
            }

            foreach (var name in changed.Except(detours.Select(detour => detour.Name)))
            {
                Move(name.Path, name.NewPath);
            }

            foreach (var (name, between) in detours)
            {
                Move(between, name.NewPath);
            }
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return new($"Nothing was renamed. {problem.Message}{TakeBack(done)}", []);
        }

        return new(null, [.. changed.Select(name => new NewName(name.NewPath, name.OldName))]);

        void Move(string from, string to)
        {
            // Never over another file. Windows says no when there is one by now.
            File.Move(from, to, overwrite: false);
            done.Push((from, to));
        }
    }

    /// <returns>What to add when some files couldn't get their old name back.</returns>
    private static string TakeBack(Stack<(string From, string To)> done)
    {
        var stuck = 0;

        while (done.TryPop(out var move))
        {
            try
            {
                File.Move(move.To, move.From, overwrite: false);
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                stuck++;
            }
        }

        return stuck == 0 ? "" : $" But {stuck} of the files couldn't get the old name back.";
    }
}
