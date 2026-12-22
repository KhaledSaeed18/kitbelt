namespace Kitbelt.Pages;

/// <summary>
/// One look at one tool. The same page shows many tools, one after the other, because WinUI never gives
/// back all the memory of a page. So what was begun for one tool must not end up at the next.
/// </summary>
internal sealed class Visit
{
    /// <summary>Whether something runs in the background.</summary>
    public bool IsWorking { get; set; }

    /// <summary>Whether something changed since that began.</summary>
    public bool IsOutdated { get; set; }
}
