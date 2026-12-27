using Kitbelt.Core;

namespace Kitbelt.Tools.Layouts;

/// <summary>Reads and changes windows.json.</summary>
internal sealed class LayoutFile(string folder)
{
    // The page and an action may read or write it at the same time.
    private static readonly Lock OneAtATime = new();

    private readonly JsonFile<WindowSettings> _file = new(System.IO.Path.Combine(folder, "windows.json"), WindowJson.Readable.Windows);

    public string Path => _file.Path;

    /// <summary>What is wrong with the file, or null.</summary>
    public string? Problem { get; private set; }

    public WindowSettings Read()
    {
        lock (OneAtATime)
        {
            _file.Load();
            Problem = _file.Problem;
            return _file.Value;
        }
    }

    /// <summary>The user's places, or the usual ones when there are none or they have a mistake.</summary>
    public IReadOnlyList<WindowPlace> Places() =>
        Read().Places is { } lines && WindowPlace.Read(string.Join('\n', lines)) is { Problem: null, Places: { Count: > 0 } places }
            ? places
            : WindowPlace.Usual;

    /// <returns>Why that isn't possible, or null when it is done.</returns>
    public string? Change(Func<WindowSettings, WindowSettings> change)
    {
        lock (OneAtATime)
        {
            var before = Read();

            if (Problem is not null)
            {
                return $"windows.json can't be read. {Problem}";
            }

            _file.Save(change(before));
            return _file.Problem is { } mistake ? $"This can't be saved. {mistake}" : null;
        }
    }
}
