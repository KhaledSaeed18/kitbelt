namespace Kitbelt.Core;

/// <summary>The tools on the home page: the pinned ones and the ones used last.</summary>
public sealed class HomeTools
{
    private const int MaxRecent = 12;

    private Dictionary<string, Tool> _tools;
    private List<string> _pinned = [];
    private List<string> _recent = [];

    public HomeTools(IReadOnlyList<Tool> tools)
    {
        _tools = tools.ToDictionary(tool => tool.Id);
    }

    /// <summary>Raised when a tool is pinned, moved, unpinned or used, or when there are other tools.</summary>
    public event Action? Changed;

    /// <summary>The pinned tools, in the order the user gave them. A new one comes last.</summary>
    public IReadOnlyList<Tool> Pinned => Find(_pinned);

    /// <summary>The tools used last, newest first. Pinned ones are already shown, so they are left out.</summary>
    public IReadOnlyList<Tool> Recent => Find(_recent.Except(_pinned));

    /// <summary>The ids to save. They include tools this Kitbelt doesn't have, so their pins aren't lost.</summary>
    public IReadOnlyList<string> PinnedIds => _pinned;

    /// <inheritdoc cref="PinnedIds"/>
    public IReadOnlyList<string> RecentIds => _recent;

    /// <summary>Takes over what was saved.</summary>
    public void Restore(IEnumerable<string> pinned, IEnumerable<string> recent)
    {
        // A file edited by hand can hold null in place of an id.
        _pinned = [.. pinned.Where(id => id is not null).Distinct()];
        _recent = [.. recent.Where(id => id is not null).Distinct().Take(MaxRecent)];
        Changed?.Invoke();
    }

    /// <summary>Shows only these tools from now on. The pins of the others stay for when they are back.</summary>
    public void Use(IReadOnlyList<Tool> tools)
    {
        _tools = tools.ToDictionary(tool => tool.Id);
        Changed?.Invoke();
    }

    public bool IsPinned(Tool tool) => _pinned.Contains(tool.Id);

    public void SetPinned(Tool tool, bool pinned)
    {
        _pinned.Remove(tool.Id);

        if (pinned)
        {
            _pinned.Add(tool.Id);
        }

        Changed?.Invoke();
    }

    /// <summary>Puts a pinned tool where another one is. That one and those between them make room.</summary>
    public void Move(Tool tool, Tool place)
    {
        var from = _pinned.IndexOf(tool.Id);
        var to = _pinned.IndexOf(place.Id);

        if (from < 0 || to < 0 || from == to)
        {
            return;
        }

        _pinned.RemoveAt(from);
        _pinned.Insert(to, tool.Id);
        Changed?.Invoke();
    }

    public void MarkUsed(Tool tool)
    {
        _recent.Remove(tool.Id);
        _recent.Insert(0, tool.Id);

        if (_recent.Count > MaxRecent)
        {
            _recent.RemoveAt(MaxRecent);
        }

        Changed?.Invoke();
    }

    private Tool[] Find(IEnumerable<string> ids) =>
        [.. ids.Where(_tools.ContainsKey).Select(id => _tools[id])];
}
