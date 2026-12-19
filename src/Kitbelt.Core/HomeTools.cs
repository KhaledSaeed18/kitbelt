namespace Kitbelt.Core;

/// <summary>The tools on the home page: the pinned ones and the ones used last.</summary>
public sealed class HomeTools
{
    private const int MaxRecent = 12;

    private readonly List<Tool> _pinned = [];
    private readonly List<Tool> _recent = [];

    /// <summary>Raised when a tool is pinned, unpinned or used.</summary>
    public event Action? Changed;

    /// <summary>The pinned tools, in the order they were pinned.</summary>
    public IReadOnlyList<Tool> Pinned => _pinned;

    /// <summary>The tools used last, newest first. Pinned ones are already shown, so they are left out.</summary>
    public IReadOnlyList<Tool> Recent => [.. _recent.Where(tool => !IsPinned(tool))];

    public bool IsPinned(Tool tool) => _pinned.Contains(tool);

    public void SetPinned(Tool tool, bool pinned)
    {
        _pinned.Remove(tool);

        if (pinned)
        {
            _pinned.Add(tool);
        }

        Changed?.Invoke();
    }

    public void MarkUsed(Tool tool)
    {
        _recent.Remove(tool);
        _recent.Insert(0, tool);

        if (_recent.Count > MaxRecent)
        {
            _recent.RemoveAt(MaxRecent);
        }

        Changed?.Invoke();
    }
}
