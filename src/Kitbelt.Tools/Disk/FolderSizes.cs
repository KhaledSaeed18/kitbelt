using System.IO.Enumeration;
using Kitbelt.Core;

namespace Kitbelt.Tools.Disk;

/// <summary>
/// Measures folders in the background, one after the other, so that a list can show what is known already. It stops when
/// nobody asks any more.
/// </summary>
internal sealed class FolderSizes(Func<string, CancellationToken, long> measure, TimeSpan patience)
{
    private static readonly TimeSpan RememberFor = TimeSpan.FromMinutes(10);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, (long Size, DateTime At)> _known = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _waiting = [];
    private CancellationTokenSource _stop = new();
    private DateTime _asked;
    private bool _isWorking;

    /// <summary>For the page, which asks every few seconds while it is open.</summary>
    public static FolderSizes Shared { get; } = new(Measure, TimeSpan.FromSeconds(10));

    /// <summary>The size in bytes, or null while it isn't known yet.</summary>
    public long? Of(string folder)
    {
        lock (_lock)
        {
            _asked = DateTime.UtcNow;
            var isKnown = _known.TryGetValue(folder, out var known);

            if ((!isKnown || DateTime.UtcNow - known.At > RememberFor) && !_waiting.Contains(folder, StringComparer.OrdinalIgnoreCase))
            {
                _waiting.Add(folder);
            }

            if (_waiting.Count > 0 && !_isWorking)
            {
                _isWorking = true;
                _stop = new();
                OwnThread.Run(Work);
            }

            return isKnown ? known.Size : null;
        }
    }

    /// <summary>For a folder that has just changed.</summary>
    public void Forget(string folder)
    {
        lock (_lock)
        {
            _known.Remove(folder);
        }
    }

    private void Work()
    {
        using var watch = new Timer(_ =>
        {
            lock (_lock)
            {
                if (DateTime.UtcNow - _asked > patience)
                {
                    _stop.Cancel();
                }
            }
        }, null, patience, TimeSpan.FromSeconds(1));

        while (true)
        {
            string folder;

            lock (_lock)
            {
                if (_waiting.Count == 0 || _stop.IsCancellationRequested)
                {
                    _waiting.Clear();
                    _isWorking = false;
                    return;
                }

                folder = _waiting[0];
            }

            long? size = null;

            try
            {
                size = measure(folder, _stop.Token);
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                size = 0;
            }
            catch (OperationCanceledException)
            {
                // Nobody looks at it any more.
            }

            lock (_lock)
            {
                _waiting.Remove(folder);

                if (size is { } bytes)
                {
                    _known[folder] = (bytes, DateTime.UtcNow);
                }
            }
        }
    }

    /// <summary>All files in it, without what is behind links.</summary>
    internal static long Measure(string folder, CancellationToken stop)
    {
        var files = new FileSystemEnumerable<long>(folder, (ref FileSystemEntry entry) => entry.Length, new()
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = 0,
        })
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) => !entry.IsDirectory,
            ShouldRecursePredicate = (ref FileSystemEntry entry) => (entry.Attributes & FileAttributes.ReparsePoint) == 0,
        };

        long size = 0;

        foreach (var length in files)
        {
            stop.ThrowIfCancellationRequested();
            size += length;
        }

        return size;
    }
}
